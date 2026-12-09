param(
    [string]$DotNetExe,
    [string]$UnityExe,
    [switch]$PrepareVideoDependencies,
    [switch]$BuildWindows,
    [string]$ClipA,
    [string]$ClipB
)
. (Join-Path $PSScriptRoot 'unity-common.ps1')
[void][IO.Directory]::CreateDirectory($unityLogs)
$checks = [Collections.Generic.List[object]]::new()
function Record([string]$Name, [string]$Status, [string]$Detail) {
    $checks.Add([pscustomobject]@{ Name = $Name; Status = $Status; Detail = $Detail })
    Write-Host "$Name : $Status - $Detail"
}
function Run-DotNet {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Arguments)
    & $DotNetExe @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments -join ' ') failed ($LASTEXITCODE)." }
}
Push-Location $repoRoot
try {
    if (-not $DotNetExe) {
        $command = Get-Command dotnet -ErrorAction SilentlyContinue
        if ($command) { $DotNetExe = $command.Source }
    }
    $sdks = if ($DotNetExe) { & $DotNetExe --list-sdks } else { @() }
    if ($sdks -match '^10\.') {
        Record '.NET SDK' 'PASS' ($sdks -join '; ')
        Run-DotNet -Arguments @('restore', 'PitchAnalyzer.sln')
        Run-DotNet -Arguments @('build', 'PitchAnalyzer.sln', '--no-restore')
        Run-DotNet -Arguments @('test', 'PitchAnalyzer.sln', '--no-build', '--logger', 'trx;LogFileName=stage6.trx', '--results-directory', (Join-Path $unityLogs 'Stage6/TestResults'))
        Run-DotNet -Arguments @('run', '--project', 'samples/PitchAnalyzer.Sample', '--no-build', '--', '--export', (Join-Path $unityLogs 'Stage6/Comparison'))
        Run-DotNet -Arguments @('run', '--project', 'samples/PitchAnalyzer.Sample', '--no-build', '--', '--suite', '--export', (Join-Path $unityLogs 'Stage6/Synthetic'))
        Run-DotNet -Arguments @('run', '--project', 'tools/PitchAnalyzer.StaticChecks', '--', $unityAssets)
        & (Join-Path $PSScriptRoot 'sync-core.ps1') -DotNetExe $DotNetExe
        Record '.NET validation' 'PASS' 'Build, tests, console, synthetic suite, syntax check and Core synchronization completed.'
    } else { Record '.NET validation' 'SKIP' 'A .NET 10 SDK is missing. Pass -DotNetExe; Unity installation is not required.' }

    if ($PrepareVideoDependencies) {
        & (Join-Path $PSScriptRoot 'install-mediapipe.ps1')
        & (Join-Path $PSScriptRoot 'install-ffmpeg.ps1')
    }
    $assetsReady = $true
    $package = Join-Path $unityProject 'Packages/com.github.homuler.mediapipe/package.json'
    if (Test-Path -LiteralPath $package) {
        $installed = Get-Content -LiteralPath $package -Raw | ConvertFrom-Json
        if ($installed.version -ne '0.16.3') { throw 'MediaPipe version must remain 0.16.3.' }
        Record 'MediaPipe package' 'PASS' '0.16.3'
    } else { $assetsReady = $false; Record 'MediaPipe package' 'SKIP' 'Local package missing; use -PrepareVideoDependencies when downloads are permitted.' }
    foreach ($file in 'Runtime/Plugins/mediapipe_c.dll', 'Runtime/Plugins/Protobuf/Google.Protobuf.dll') {
        $path = Join-Path $unityProject "Packages/com.github.homuler.mediapipe/$file"
        if (-not (Test-Path -LiteralPath $path)) { $assetsReady = $false; Record $file 'SKIP' 'MediaPipe native dependency missing.' }
    }
    $models = @{
        lite = '59929e1d1ee95287735ddd833b19cf4ac46d29bc7afddbbf6753c459690d574a'
        full = '5134a3aad27a58b93da0088d431f366da362b44e3ccfbe3462b3827a839011b1'
        heavy = '64437af838a65d18e5ba7a0d39b465540069bc8aae8308de3e318aad31fcbc7b'
    }
    foreach ($model in $models.Keys) {
        $path = Join-Path $unityProject "Assets/StreamingAssets/Models/pose_landmarker_$model.task"
        if (Test-Path -LiteralPath $path) {
            if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $models[$model]) { throw "Model checksum mismatch: $model" }
            Record "Model $model" 'PASS' 'SHA-256 verified'
        } else { $assetsReady = $false; Record "Model $model" 'SKIP' 'Model file missing.' }
    }
    foreach ($name in 'ffmpeg', 'ffprobe') {
        $path = Join-Path $unityProject "FFmpeg/$name.exe"
        if (Test-Path -LiteralPath $path) {
            $version = & $path -version
            if ($LASTEXITCODE -ne 0) { throw "$name cannot execute." }
            Record $name 'PASS' $version[0]
        } else { $assetsReady = $false; Record $name 'SKIP' 'Local video executable missing.' }
    }
    $manifest = Get-Content (Join-Path $unityProject 'Packages/manifest.json') -Raw | ConvertFrom-Json
    foreach ($name in 'com.unity.ugui', 'com.unity.modules.video', 'com.unity.modules.jsonserialize') {
        if (-not $manifest.dependencies.PSObject.Properties[$name]) { throw "Missing Unity manifest dependency: $name" }
    }
    Record 'Unity manifest' 'PASS' 'Required dependency declarations present; package restore needs Editor.'
    $editor = $null
    if ($UnityExe) { $editor = Resolve-UnityEditor $UnityExe }
    else { try { $editor = Resolve-UnityEditor } catch { Record 'Unity Editor' 'SKIP' $_.Exception.Message } }
    if ($editor -and $assetsReady -and ($sdks -match '^10\.')) {
        $expected = [regex]::Match([IO.File]::ReadAllText((Join-Path $unityProject 'ProjectSettings/ProjectVersion.txt')), '(?m)^m_EditorVersion: (\S+)').Groups[1].Value
        $version = & $editor -version
        if (($version -join '') -notmatch [regex]::Escape($expected)) { throw "Expected Unity $expected; found $version" }
        & (Join-Path $PSScriptRoot 'validate-unity.ps1') -UnityExe $editor -DotNetExe $DotNetExe
        Record 'Unity compile and Play Mode' 'PASS' 'Existing scene smoke test including Stage 6 model checks passed.'
        if ($ClipA -and $ClipB) {
            & (Join-Path $PSScriptRoot 'validate-video.ps1') -ClipA $ClipA -ClipB $ClipB -UnityExe $editor -DotNetExe $DotNetExe
            Record 'MP4 Play Mode' 'PASS' 'Video regression executed; this does not establish pitching accuracy.'
        } else { Record 'MP4 Play Mode' 'SKIP' 'Pass -ClipA and -ClipB with appropriate input clips.' }
        if ($BuildWindows) {
            Assert-UnityProjectClosed
            $log = Invoke-UnityBatch -Executable $editor -Arguments "-quit -buildTarget Win64 -projectPath `"$unityProject`" -executeMethod PitchAnalyzer.Unity.Pose.MediaPipeTestSceneBuilder.BuildWindows" -LogName 'stage6-win64'
            if (-not (Select-String -LiteralPath $log -Pattern 'PITCH_ANALYZER_WIN64_BUILD_OK' -SimpleMatch -Quiet)) { throw 'Windows build completion marker missing.' }
            $target = Join-Path $unityLogs 'Windows/FFmpeg'
            [void][IO.Directory]::CreateDirectory($target)
            foreach ($file in 'ffmpeg.exe','ffprobe.exe','LICENSE') {
                $source = Join-Path $unityProject "FFmpeg/$file"
                if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination $target -Force }
            }
            Record 'Windows x64' 'PASS' 'BuildLogs/Windows/PitchAnalyzer.exe'
        } else { Record 'Windows x64' 'SKIP' 'Use -BuildWindows to build the player.' }
    } else {
        Record 'Unity compile and Play Mode' 'SKIP' 'Editor, local video dependencies, or SDK missing. See docs/PendingUnityTests.md.'
        Record 'Windows x64' 'SKIP' 'Requires the same dependencies and -BuildWindows.'
    }
} catch { Record 'Validation' 'FAIL' $_.Exception.Message; throw }
finally {
    $checks | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $unityLogs 'stage6-validation.json') -Encoding UTF8
    Pop-Location
}
