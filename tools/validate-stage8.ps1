param([string]$DotNetExe, [string]$PythonExe, [switch]$RunStage7VideoSuite)
. (Join-Path $PSScriptRoot 'unity-common.ps1')
if (-not $DotNetExe) { $DotNetExe = (Get-Command dotnet -ErrorAction Stop).Source }
if (-not $PythonExe) { $PythonExe = Join-Path $repoRoot '.venv-stage7/Scripts/python.exe' }
function Run-Checked([string]$Executable, [string[]]$Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Validation failed: $Executable $($Arguments -join ' ')" }
}
$oldPythonPath=$env:PYTHONPATH
Push-Location $repoRoot
try {
    $env:PYTHONPATH=Join-Path $repoRoot 'python'
    $output=Join-Path $repoRoot 'BuildLogs/Stage8'
    Run-Checked $DotNetExe @('restore','PitchAnalyzer.sln')
    Run-Checked $DotNetExe @('build','PitchAnalyzer.sln','--no-restore')
    Run-Checked $DotNetExe @('test','PitchAnalyzer.sln','--no-build','--logger','trx;LogFileName=stage8.trx','--results-directory',"$output/Tests")
    Run-Checked $DotNetExe @('run','--project','samples/PitchAnalyzer.Sample','--no-build')
    Run-Checked $DotNetExe @('run','--project','samples/PitchAnalyzer.Sample','--no-build','--','--suite','--export',"$output/PoseRegression")
    Run-Checked $DotNetExe @('run','--project','tools/PitchAnalyzer.Dashboard','--no-build','--','--export-only')
    [void][IO.Directory]::CreateDirectory((Join-Path $repoRoot 'preview'))
    Copy-Item -LiteralPath "$output/dashboard.html" -Destination 'preview/dashboard.html'
    Copy-Item -LiteralPath "$output/report.json" -Destination 'preview/dashboard.json'
    Copy-Item -LiteralPath "$output/report.csv" -Destination 'preview/report.csv'
    Run-Checked $PythonExe @('-m','pytest','python/tests','-q',"--junitxml=$output/python-tests.xml")
    if ($RunStage7VideoSuite) { Run-Checked $PythonExe @('python/verify_stage7.py','--dotnet',$DotNetExe,'--output',"$output/BallRegression") }
    Run-Checked $DotNetExe @('run','--project','tools/PitchAnalyzer.StaticChecks','--','UnityProject/Assets')
    & (Join-Path $PSScriptRoot 'sync-core.ps1') -DotNetExe $DotNetExe
    if ($LASTEXITCODE -ne 0) { throw 'Core DLL sync failed' }
    Write-Host 'Unity compilation / Play Mode / Windows build: NOT RUN. Unity/Hub are never installed or launched by this script.'
    Write-Host "Preview: $repoRoot/preview/dashboard.html; local server: dotnet run --project tools/PitchAnalyzer.Dashboard"
} finally { $env:PYTHONPATH=$oldPythonPath;Pop-Location }
