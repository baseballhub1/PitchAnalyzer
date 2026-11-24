param([string]$Archive)
. (Join-Path $PSScriptRoot 'unity-common.ps1')

$version = '9.1'
$sha256 = '835b9a733445ba7a56a37a26cf7bde84e2f3ce7da2a8ec984276bb2abb1b922c'
$cache = Join-Path $unityLogs 'FFmpeg'
[void][IO.Directory]::CreateDirectory($cache)
if (-not $Archive) {
    $Archive = Join-Path $cache "ffmpeg-$version.7z"
    if (-not (Test-Path -LiteralPath $Archive -PathType Leaf)) {
        $url = "https://github.com/GyanD/codexffmpeg/releases/download/$version/ffmpeg-$version-essentials_build.7z"
        & curl.exe -fLsS --retry 2 --max-time 180 $url -o "$Archive.download"
        if ($LASTEXITCODE -ne 0) { throw 'FFmpeg download failed.' }
        if ((Get-FileHash -LiteralPath "$Archive.download").Hash -ne $sha256) { throw 'FFmpeg download checksum mismatch.' }
        Move-Item -LiteralPath "$Archive.download" -Destination $Archive
    }
}
if ((Get-FileHash -LiteralPath $Archive).Hash -ne $sha256) { throw 'FFmpeg archive checksum mismatch.' }
$extract = Join-Path $cache ('extract-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($extract)
& tar.exe -xf $Archive -C $extract
if ($LASTEXITCODE -ne 0) { throw 'FFmpeg extraction failed.' }
$source = Join-Path $extract "ffmpeg-$version-essentials_build"
$destination = Join-Path $unityProject 'FFmpeg'
[void][IO.Directory]::CreateDirectory($destination)
foreach ($name in 'ffmpeg.exe', 'ffprobe.exe') {
    Copy-Item -LiteralPath (Join-Path $source "bin/$name") -Destination $destination -Force
}
Copy-Item -LiteralPath (Join-Path $source 'LICENSE') -Destination $destination -Force
Write-Host "FFmpeg and FFprobe $version installed in $destination"
