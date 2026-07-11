# Publish the Vigil beacon and install it where the global hooks expect it.
# ASCII-only (avoids the PS 5.1 BOM pitfall for .ps1 files).
#
# The hooks in ~/.claude/settings.json reference:
#   %LOCALAPPDATA%\Vigil\bin\beacon.exe
# Run this after changing beacon source. (NativeAOT is preferred but needs the MSVC toolchain;
# this falls back to a framework-dependent single file.)
$ErrorActionPreference = 'Stop'

$proj = Join-Path $PSScriptRoot '..\src\Vigil.Beacon\Vigil.Beacon.csproj'
$pub  = Join-Path $PSScriptRoot '..\src\Vigil.Beacon\bin\Release\net8.0\win-x64\publish\beacon.exe'
$dest = Join-Path $env:LOCALAPPDATA 'Vigil\bin'

Write-Host "Publishing beacon..."
dotnet publish $proj -c Release --nologo | Out-Null

New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item $pub (Join-Path $dest 'beacon.exe') -Force

Write-Host "Installed: $dest\beacon.exe"
