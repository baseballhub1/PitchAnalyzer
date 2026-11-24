param([string]$UnityExe, [string]$DotNetExe)
. (Join-Path $PSScriptRoot 'unity-common.ps1')

$editor = Resolve-UnityEditor $UnityExe
& (Join-Path $PSScriptRoot 'setup-unity.ps1') -UnityExe $editor -DotNetExe $DotNetExe
Assert-UnityProjectClosed
$log = Invoke-UnityBatch -Executable $editor -Arguments "-buildTarget Win64 -projectPath `"$unityProject`" -executeMethod PitchAnalyzer.Unity.Editor.UnitySmokeTest.Run" -LogName 'validation' -TimeoutSeconds 180
if (-not (Select-String -LiteralPath $log -Pattern 'PITCH_ANALYZER_UNITY_SMOKE_OK' -SimpleMatch -Quiet)) {
    throw "Unity smoke test completion marker was not found: $log"
}
Write-Host 'Unity Play Mode smoke test passed.'
