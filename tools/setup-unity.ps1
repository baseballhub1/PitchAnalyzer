param([string]$UnityExe, [string]$DotNetExe)
. (Join-Path $PSScriptRoot 'unity-common.ps1')

$editor = Resolve-UnityEditor $UnityExe
Assert-UnityProjectClosed
& (Join-Path $PSScriptRoot 'sync-core.ps1') -DotNetExe $DotNetExe
$versionFile = Join-Path $unityProject 'ProjectSettings/ProjectVersion.txt'
if (-not (Test-Path -LiteralPath $versionFile -PathType Leaf)) {
    # The integration assets already exist. Let Unity generate its defaults in a clean project.
    $stagingRoot = Join-Path $unityLogs ('Bootstrap-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($stagingRoot)
    $staging = Join-Path $stagingRoot 'PitchAnalyzer'
    $null = Invoke-UnityBatch -Executable $editor -Arguments "-quit -buildTarget Win64 -createProject `"$staging`"" -LogName 'create'
    $generatedVersion = Join-Path $staging 'ProjectSettings/ProjectVersion.txt'
    if (-not (Test-Path -LiteralPath $generatedVersion)) { throw 'Unity did not generate a project.' }
    foreach ($folder in 'ProjectSettings','Packages') {
        $source = Join-Path $staging $folder
        $destination = Join-Path $unityProject $folder
        [void][IO.Directory]::CreateDirectory($destination)
        foreach ($item in Get-ChildItem -LiteralPath $source -File) {
            $target = Join-Path $destination $item.Name
            if ($item.Name -ne 'ProjectVersion.txt' -and -not (Test-Path -LiteralPath $target)) {
                Copy-Item -LiteralPath $item.FullName -Destination $target
            }
        }
    }
    Copy-Item -LiteralPath $generatedVersion -Destination $versionFile
    $resolvedRoot = (Resolve-Path -LiteralPath $unityLogs).Path.TrimEnd('\') + '\'
    $resolvedStaging = (Resolve-Path -LiteralPath $stagingRoot).Path
    if ($resolvedStaging.StartsWith($resolvedRoot, [StringComparison]::OrdinalIgnoreCase)) {
        Remove-Item -LiteralPath $resolvedStaging -Force -Recurse
    }
}

$manifestFile = Join-Path $unityProject 'Packages/manifest.json'
if (-not (Test-Path -LiteralPath $manifestFile)) { throw 'Unity Packages/manifest.json is missing.' }
$manifest = [IO.File]::ReadAllText($manifestFile) | ConvertFrom-Json
if ($null -eq $manifest.dependencies) { throw 'Unity package manifest does not declare a dependencies object.' }
$requiredPackages = @{ 'com.unity.ugui' = '2.0.0'; 'com.unity.modules.jsonserialize' = '1.0.0'; 'com.unity.modules.imageconversion' = '1.0.0'; 'com.unity.modules.unitywebrequest' = '1.0.0' }
$manifestChanged = $false
foreach ($name in $requiredPackages.Keys) {
    if ($null -eq $manifest.dependencies.PSObject.Properties[$name]) {
        $manifest.dependencies | Add-Member -NotePropertyName $name -NotePropertyValue $requiredPackages[$name]
        $manifestChanged = $true
    }
}
if ($manifestChanged) {
    [IO.File]::WriteAllText($manifestFile, ($manifest | ConvertTo-Json -Depth 64), [Text.UTF8Encoding]::new($false))
}
Assert-UnityProjectClosed
$null = Invoke-UnityBatch -Executable $editor -Arguments "-quit -buildTarget Win64 -projectPath `"$unityProject`" -executeMethod PitchAnalyzer.Unity.Editor.MainSceneBuilder.Create" -LogName 'scene'
$scene = Join-Path $unityAssets 'Scenes/MainScene.unity'
if (-not (Test-Path -LiteralPath $scene -PathType Leaf)) { throw 'MainScene was not generated.' }
Write-Host "Unity project: $unityProject"
