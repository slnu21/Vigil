# Build a self-contained, portable Vigil bundle you can copy to another Windows PC.
# Produces dist\Vigil-portable\ (and a .zip). The target needs NO .NET runtime.
#
# Usage: powershell -ExecutionPolicy Bypass -File tools\publish.ps1 [-NoZip]
# ASCII-only.
param([switch]$NoZip)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$out  = Join-Path $repo 'dist\Vigil-portable'
$rid  = 'win-x64'

Write-Host "== Publishing Vigil portable bundle ==" -ForegroundColor Cyan
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null

# 1. Vigil app: self-contained folder (WPF -> not single-file, for reliability)
Write-Host "Publishing app (self-contained)..."
dotnet publish (Join-Path $repo 'src\Vigil\Vigil.csproj') -c Release -r $rid --self-contained true `
    -p:PublishSingleFile=false -o (Join-Path $out 'app') --nologo | Out-Null

# 2. beacon: self-contained single-file exe
Write-Host "Publishing beacon (self-contained single-file)..."
$beaconPub = Join-Path $repo 'src\Vigil.Beacon\bin\pub-sc'
if (Test-Path $beaconPub) { Remove-Item $beaconPub -Recurse -Force }
dotnet publish (Join-Path $repo 'src\Vigil.Beacon\Vigil.Beacon.csproj') -c Release -r $rid --self-contained true `
    -p:PublishSingleFile=true -o $beaconPub --nologo | Out-Null
Copy-Item (Join-Path $beaconPub 'beacon.exe') (Join-Path $out 'beacon.exe') -Force

# 3. sprites: the processed (transparent) PNGs + manifests, not the green-screen -src originals
$sprOut = Join-Path $out 'sprites'
New-Item -ItemType Directory -Force $sprOut | Out-Null
$sprSrc = Join-Path $repo 'assets\sprites'
Get-ChildItem $sprSrc -Filter *.json | Copy-Item -Destination $sprOut -Force
Get-ChildItem $sprSrc -Filter *.png | Where-Object { $_.Name -notlike '*-src.png' } |
    Copy-Item -Destination $sprOut -Force

# 4. installer scripts + readme
Copy-Item (Join-Path $PSScriptRoot 'installer\install.ps1')   $out -Force
Copy-Item (Join-Path $PSScriptRoot 'installer\uninstall.ps1') $out -Force
Copy-Item (Join-Path $PSScriptRoot 'installer\README.md')     $out -Force

# 5. zip
if (-not $NoZip) {
    $zip = Join-Path $repo 'dist\Vigil-portable.zip'
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path (Join-Path $out '*') -DestinationPath $zip
    Write-Host "Zip: $zip"
}

$size = [math]::Round(((Get-ChildItem $out -Recurse | Measure-Object Length -Sum).Sum / 1MB), 1)
Write-Host "== Bundle ready: $out  (${size} MB) ==" -ForegroundColor Green
Write-Host "Copy the folder (or .zip) to the other PC, then run install.ps1 there."
