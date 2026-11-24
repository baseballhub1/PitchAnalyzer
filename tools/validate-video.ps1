param(
    [Parameter(Mandatory)][string]$ClipA,
    [Parameter(Mandatory)][string]$ClipB,
    [string]$UnityExe,
    [string]$DotNetExe,
    [switch]$Fixture,
    [switch]$BuildWindows
)
. (Join-Path $PSScriptRoot 'unity-common.ps1')

$editor = Resolve-UnityEditor $UnityExe
$pathA = (Resolve-Path -LiteralPath $ClipA).Path
$pathB = (Resolve-Path -LiteralPath $ClipB).Path
Assert-UnityProjectClosed
& (Join-Path $PSScriptRoot 'setup-unity.ps1') -UnityExe $editor -DotNetExe $DotNetExe

$oldA = $env:PITCHANALYZER_VIDEO_A
$oldB = $env:PITCHANALYZER_VIDEO_B
$oldFixture = $env:PITCHANALYZER_VIDEO_FIXTURE
try {
    $env:PITCHANALYZER_VIDEO_A = $pathA
    $env:PITCHANALYZER_VIDEO_B = $pathB
    $env:PITCHANALYZER_VIDEO_FIXTURE = if ($Fixture) { '1' } else { $null }
    $videoArguments = '-force-d3d11 -buildTarget Win64 -projectPath "{0}" -executeMethod PitchAnalyzer.Unity.Pose.VideoBatchTest.Run' -f $unityProject
    $log = Invoke-UnityBatch -Executable $editor -Arguments $videoArguments -LogName 'video-play' -TimeoutSeconds 270 -Graphics
    if (-not (Select-String -LiteralPath $log -Pattern 'PITCH_ANALYZER_STAGE4_VIDEO_OK' -SimpleMatch -Quiet)) {
        throw "Video Play Mode verification failed. Log: $log"
    }
    Select-String -LiteralPath $log -Pattern 'PITCH_ANALYZER_STAGE4_' | ForEach-Object Line
}
finally {
    $env:PITCHANALYZER_VIDEO_A = $oldA
    $env:PITCHANALYZER_VIDEO_B = $oldB
    $env:PITCHANALYZER_VIDEO_FIXTURE = $oldFixture
}

if ($BuildWindows) {
    Assert-UnityProjectClosed
    $videoArguments = '-quit -buildTarget Win64 -projectPath "{0}" -executeMethod PitchAnalyzer.Unity.Pose.MediaPipeTestSceneBuilder.BuildWindows' -f $unityProject
    $build = Invoke-UnityBatch -Executable $editor -Arguments $videoArguments -LogName 'video-win64'
    if (-not (Select-String -LiteralPath $build -Pattern 'PITCH_ANALYZER_WIN64_BUILD_OK' -SimpleMatch -Quiet)) {
        throw "Windows build failed. Log: $build"
    }
    $ffmpeg = Join-Path $unityProject 'FFmpeg'
    if ((Test-Path -LiteralPath (Join-Path $ffmpeg 'ffmpeg.exe')) -and
        (Test-Path -LiteralPath (Join-Path $ffmpeg 'ffprobe.exe'))) {
        $target = Join-Path $unityLogs 'Windows/FFmpeg'
        [void][IO.Directory]::CreateDirectory($target)
        foreach ($name in 'ffmpeg.exe', 'ffprobe.exe', 'LICENSE') {
            $source = Join-Path $ffmpeg $name
            if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination $target -Force }
        }
    }
}
