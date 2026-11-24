param([string]$DownloadCache = (Join-Path $env:TEMP 'PitchAnalyzer-MediaPipe'))
. (Join-Path $PSScriptRoot 'unity-common.ps1')
Assert-UnityProjectClosed
[void][IO.Directory]::CreateDirectory($DownloadCache)

function Get-VerifiedAsset([string]$Name, [string]$Url, [string]$Sha256) {
    $path = Join-Path $DownloadCache $Name
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        $partial = "$path.download"
        & curl.exe --retry 2 -fLsS $Url -o $partial
        if ($LASTEXITCODE) { throw "Download failed: $Name" }
        if ((Get-FileHash -LiteralPath $partial -Algorithm SHA256).Hash -ne $Sha256) {
            throw "Download checksum mismatch: $partial"
        }
        Move-Item -LiteralPath $partial -Destination $path
    }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $Sha256) {
        throw "Cached file checksum mismatch: $path"
    }
    return $path
}

$name = 'com.github.homuler.mediapipe'
$version = '0.16.3'
$archiveName = "$name-$version.tgz"
$archive = Get-VerifiedAsset $archiveName "https://github.com/homuler/MediaPipeUnityPlugin/releases/download/v$version/$archiveName" 'cc3e77a219e0b99618ae3be64c31a566197deedc69c1e136acf52d65d7cf2e79'
$packageRoot = Join-Path $unityProject "Packages/$name"
$packageManifest = Join-Path $packageRoot 'package.json'
if (-not (Test-Path -LiteralPath $packageRoot)) {
    $staging = Join-Path $DownloadCache ('extract-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($staging)
    & tar.exe -xzf $archive --strip-components 1 -C $staging
    if ($LASTEXITCODE -or -not (Test-Path -LiteralPath (Join-Path $staging 'package.json'))) { throw "Package extraction failed: $staging" }
    # Verify both roots before moving the extracted directory into the project.
    $cacheRoot = (Resolve-Path -LiteralPath $DownloadCache).Path.TrimEnd('\') + '\'
    $resolvedStaging = (Resolve-Path -LiteralPath $staging).Path
    $packagesRoot = (Resolve-Path -LiteralPath (Join-Path $unityProject 'Packages')).Path
    $expectedRoot = (Resolve-Path -LiteralPath $unityProject).Path.TrimEnd('\') + '\'
    if (-not $resolvedStaging.StartsWith($cacheRoot, [StringComparison]::OrdinalIgnoreCase) -or
        -not $packagesRoot.StartsWith($expectedRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Package staging or destination resolved outside the expected root.'
    }
    Move-Item -LiteralPath $resolvedStaging -Destination (Join-Path $packagesRoot $name)
}
$installed = [IO.File]::ReadAllText($packageManifest) | ConvertFrom-Json
if ($installed.name -ne $name -or $installed.version -ne $version) { throw "Unexpected embedded package: $packageManifest" }
foreach ($item in 'Runtime/Plugins/mediapipe_c.dll','Runtime/Plugins/Protobuf/Google.Protobuf.dll','LICENSE.md','Third Party Notices.md','Samples~/Solutions/Scenes/Pose Landmark Detection/Pose Landmark Detection.unity') {
    if (-not (Test-Path -LiteralPath (Join-Path $packageRoot $item) -PathType Leaf)) { throw "Missing package component: $item" }
}

$modelRoot = Join-Path $unityProject 'Assets/StreamingAssets/Models'
[void][IO.Directory]::CreateDirectory($modelRoot)
$hashes = @{
    lite = '59929e1d1ee95287735ddd833b19cf4ac46d29bc7afddbbf6753c459690d574a'
    full = '5134a3aad27a58b93da0088d431f366da362b44e3ccfbe3462b3827a839011b1'
    heavy = '64437af838a65d18e5ba7a0d39b465540069bc8aae8308de3e318aad31fcbc7b'
}
foreach ($model in 'lite','full','heavy') {
    $base = "pose_landmarker_$model"
    $asset = Get-VerifiedAsset "$base.task" "https://storage.googleapis.com/mediapipe-models/pose_landmarker/$base/float16/1/$base.task" $hashes[$model]
    $target = Join-Path $modelRoot "$base.task"
    if (Test-Path -LiteralPath $target) {
        if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $hashes[$model]) { throw "Existing model checksum mismatch: $target" }
    }
    else { Copy-Item -LiteralPath $asset -Destination $target }
}
Write-Host "Embedded MediaPipe $version and three verified Models/ assets."
