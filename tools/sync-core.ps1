param([string]$DotNetExe, [ValidateSet('Debug','Release')][string]$Configuration = 'Release')
. (Join-Path $PSScriptRoot 'unity-common.ps1')

if (-not $DotNetExe) {
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $command) { throw '.NET SDK not found. Install .NET 10 or pass -DotNetExe.' }
    $DotNetExe = $command.Source
}
$project = Join-Path $repoRoot 'src/PitchAnalyzer.Core/PitchAnalyzer.Core.csproj'
& $DotNetExe build $project -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "Core build failed (exit $LASTEXITCODE)." }
$assembly = Join-Path (Split-Path -Parent $project) "bin/$Configuration/netstandard2.1/PitchAnalyzer.Core.dll"
if (-not (Test-Path -LiteralPath $assembly -PathType Leaf)) { throw "Built assembly was not found: $assembly" }

$plugins = Join-Path $unityAssets 'Plugins'
$samples = Join-Path $unityAssets 'Resources/Samples'
[void][IO.Directory]::CreateDirectory($plugins)
[void][IO.Directory]::CreateDirectory($samples)
$target = Join-Path $plugins 'PitchAnalyzer.Core.dll'
Copy-Item -LiteralPath $assembly -Destination $target -Force
foreach ($name in 'video_a_landmarks.json','video_b_landmarks.json') {
    Copy-Item -LiteralPath (Join-Path $repoRoot "samples/$name") -Destination (Join-Path $samples $name) -Force
}
if ((Get-FileHash -LiteralPath $assembly).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
    throw 'The copied Core assembly differs from the build.'
}
Write-Host "Synced Core DLL and both sample files: $unityAssets"
