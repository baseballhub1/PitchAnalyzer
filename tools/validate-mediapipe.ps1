param([string]$UnityExe, [string]$DotNetExe, [string]$PoseImage, [string]$PoseSequence, [switch]$BuildWindows)
. (Join-Path $PSScriptRoot 'unity-common.ps1')

$editor = Resolve-UnityEditor $UnityExe
Assert-UnityProjectClosed
if ($PoseImage -and -not (Test-Path -LiteralPath $PoseImage -PathType Leaf)) { throw 'PoseImage file does not exist.' }
if ($PoseSequence -and -not (Test-Path -LiteralPath $PoseSequence)) { throw 'PoseSequence path does not exist.' }
& (Join-Path $PSScriptRoot 'install-mediapipe.ps1')
& (Join-Path $PSScriptRoot 'setup-unity.ps1') -UnityExe $editor -DotNetExe $DotNetExe

Assert-UnityProjectClosed
$null = Invoke-UnityBatch -Executable $editor -Arguments "-quit -buildTarget Win64 -projectPath `"$unityProject`" -executeMethod PitchAnalyzer.Unity.Pose.MediaPipeTestSceneBuilder.Create" -LogName 'mediapipe-scene'
if (-not (Test-Path -LiteralPath (Join-Path $unityAssets 'Scenes/MediaPipeTestScene.unity'))) { throw 'MediaPipe scene not generated.' }

Assert-UnityProjectClosed
$oldImage = $env:PITCHANALYZER_TEST_POSE_IMAGE
$oldSequence = $env:PITCHANALYZER_TEST_POSE_SEQUENCE
try {
    $env:PITCHANALYZER_TEST_POSE_IMAGE = if ($PoseImage) { (Resolve-Path -LiteralPath $PoseImage).Path } else { $null }
    $env:PITCHANALYZER_TEST_POSE_SEQUENCE = if ($PoseSequence) { (Resolve-Path -LiteralPath $PoseSequence).Path } else { $null }
    $log = Invoke-UnityBatch -Executable $editor -Arguments "-buildTarget Win64 -projectPath `"$unityProject`" -executeMethod PitchAnalyzer.Unity.Pose.MediaPipeBatchTest.Run" -LogName 'mediapipe-test' -TimeoutSeconds 240
    if (-not (Select-String -LiteralPath $log -Pattern 'PITCH_ANALYZER_MEDIAPIPE_BATCH_OK' -SimpleMatch -Quiet)) { throw "MediaPipe test did not complete: $log" }
    if ($PoseImage -and -not (Select-String -LiteralPath $log -Pattern 'PITCH_ANALYZER_MEDIAPIPE_REAL_IMAGE_OK' -SimpleMatch -Quiet)) { throw "Image test result missing: $log" }
    if ($PoseSequence -and -not (Select-String -LiteralPath $log -Pattern 'PITCH_ANALYZER_MEDIAPIPE_REAL_SEQUENCE_OK' -SimpleMatch -Quiet)) { throw "Video test result missing: $log" }
}
finally {
    $env:PITCHANALYZER_TEST_POSE_IMAGE = $oldImage
    $env:PITCHANALYZER_TEST_POSE_SEQUENCE = $oldSequence
}
Write-Host 'MediaPipe Play Mode verification completed.'


if ($BuildWindows) {
    Assert-UnityProjectClosed
    $log = Invoke-UnityBatch -Executable $editor -Arguments "-quit -buildTarget Win64 -projectPath `"$unityProject`" -executeMethod PitchAnalyzer.Unity.Pose.MediaPipeTestSceneBuilder.BuildWindows" -LogName 'mediapipe-win64'
    if (-not (Select-String -LiteralPath $log -Pattern 'PITCH_ANALYZER_WIN64_BUILD_OK' -SimpleMatch -Quiet)) { throw "Windows build result missing: $log" }
}
