param([string]$DotNetExe, [string]$PythonExe)
. (Join-Path $PSScriptRoot 'unity-common.ps1')
$output = Join-Path $unityLogs 'Stage7'
[void][IO.Directory]::CreateDirectory($output)
if (-not $DotNetExe) { $command = Get-Command dotnet -ErrorAction SilentlyContinue; if ($command) { $DotNetExe = $command.Source } }
if (-not $PythonExe) {
    $localPython = Join-Path $repoRoot '.venv-stage7/Scripts/python.exe'
    if (Test-Path -LiteralPath $localPython) { $PythonExe = $localPython }
    else { $command = Get-Command python -ErrorAction SilentlyContinue; if ($command) { $PythonExe = $command.Source } }
}
function Run-Checked {
    param([string]$Executable, [string[]]$Arguments)
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Executable $($Arguments -join ' ') failed: $LASTEXITCODE" }
}
$oldPythonPath = $env:PYTHONPATH
Push-Location $repoRoot
try {
    $env:PYTHONPATH = Join-Path $repoRoot 'python'
    if (-not $PythonExe) { throw 'Python 3.10+ required. Create a venv and install python/requirements.txt.' }
    Run-Checked -Executable $PythonExe -Arguments @('-m','pytest','python/tests','-q',"--junitxml=$output/python-tests.xml")
    $sdks = if ($DotNetExe) { & $DotNetExe --list-sdks } else { @() }
    if ($sdks -match '^10\.') {
        Run-Checked -Executable $DotNetExe -Arguments @('restore','PitchAnalyzer.sln')
        Run-Checked -Executable $DotNetExe -Arguments @('build','PitchAnalyzer.sln','--no-restore')
        Run-Checked -Executable $DotNetExe -Arguments @('test','PitchAnalyzer.sln','--no-build','--logger','trx;LogFileName=stage7.trx','--results-directory',"$output/TestResults")
        Run-Checked -Executable $DotNetExe -Arguments @('run','--project','samples/PitchAnalyzer.Sample','--no-build')
        Run-Checked -Executable $DotNetExe -Arguments @('run','--project','samples/PitchAnalyzer.Sample','--no-build','--','--suite','--export',"$output/Stage6Regression")
        Run-Checked -Executable $PythonExe -Arguments @('python/verify_stage7.py','--dotnet',$DotNetExe,'--output',"$output/Synthetic")
        Run-Checked -Executable $DotNetExe -Arguments @('run','--project','tools/PitchAnalyzer.StaticChecks','--',$unityAssets)
        & (Join-Path $PSScriptRoot 'sync-core.ps1') -DotNetExe $DotNetExe
    } else {
        Write-Host '.NET tests and C#/Python round trip: SKIP - .NET 10 SDK missing; pass -DotNetExe.'
        Run-Checked -Executable $PythonExe -Arguments @('-m','ball_tracking','synthetic',"$output/Synthetic")
    }
    Write-Host 'Unity compile / Play Mode / Windows build: SKIP. See docs/PendingUnityTests.md. Unity and Hub are never installed by this script.'
} finally { $env:PYTHONPATH = $oldPythonPath; Pop-Location }
