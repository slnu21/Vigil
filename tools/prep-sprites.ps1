# Chroma-key green-screen sprite sheets to transparent PNGs, and deploy them (with manifests)
# to the runtime sprites dir. ASCII-only (avoids the PS 5.1 BOM pitfall).
#
# Usage: .\prep-sprites.ps1            (processes every *-src.png in assets\sprites)
# The green is keyed by "green clearly dominant" so the dog's tan/grey/dark pixels survive.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$srcDir  = Join-Path $PSScriptRoot '..\assets\sprites'
$destDir = Join-Path $env:LOCALAPPDATA 'Vigil\sprites'
New-Item -ItemType Directory -Force -Path $destDir | Out-Null

function Key-Green([string]$srcPath, [string]$dstPath) {
    $bmp  = New-Object System.Drawing.Bitmap $srcPath
    $rect = New-Object System.Drawing.Rectangle 0, 0, $bmp.Width, $bmp.Height
    $data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadWrite, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $count = $data.Stride * $bmp.Height
    $buf = New-Object byte[] $count
    [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $buf, 0, $count)

    # BGRA byte order
    for ($i = 0; $i -lt $count; $i += 4) {
        $b = $buf[$i]; $g = $buf[$i + 1]; $r = $buf[$i + 2]
        if ($g -gt 140 -and ($g - $r) -gt 55 -and ($g - $b) -gt 55) {
            $buf[$i] = 0; $buf[$i + 1] = 0; $buf[$i + 2] = 0; $buf[$i + 3] = 0
        }
    }

    [System.Runtime.InteropServices.Marshal]::Copy($buf, 0, $data.Scan0, $count)
    $bmp.UnlockBits($data)
    $bmp.Save($dstPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

Get-ChildItem $srcDir -Filter '*-src.png' | ForEach-Object {
    $name = $_.BaseName -replace '-src$', ''
    $out  = Join-Path $srcDir "$name.png"
    Write-Host "keying $($_.Name) -> $name.png"
    Key-Green $_.FullName $out
    Copy-Item $out (Join-Path $destDir "$name.png") -Force
    $manifest = Join-Path $srcDir "$name.json"
    if (Test-Path $manifest) { Copy-Item $manifest (Join-Path $destDir "$name.json") -Force }
}

Write-Host "deployed to $destDir"
