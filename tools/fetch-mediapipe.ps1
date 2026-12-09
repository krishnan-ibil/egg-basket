# Downloads the MediaPipe Unity Plugin package referenced by Packages/manifest.json (~290 MB, not kept in git).
$ErrorActionPreference = 'Stop'
$version = '0.16.3'
$dest = Join-Path $PSScriptRoot "..\Packages\com.github.homuler.mediapipe-$version.tgz"
if (Test-Path $dest) { Write-Host "Already present: $dest"; exit 0 }
$url = "https://github.com/homuler/MediaPipeUnityPlugin/releases/download/v$version/com.github.homuler.mediapipe-$version.tgz"
Write-Host "Downloading $url"
Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $dest
Write-Host "Saved $dest"
