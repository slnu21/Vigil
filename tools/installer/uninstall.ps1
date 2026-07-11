# Vigil uninstaller -- removes hooks, the statusline wrapper, and installed files.
# Keeps your settings + memo unless -Purge.
#
# Usage: powershell -ExecutionPolicy Bypass -File uninstall.ps1 [-Purge]
# ASCII-only.
param(
    [string]$Dest = (Join-Path $env:LOCALAPPDATA 'Vigil'),
    [string]$SettingsPath = '',
    [switch]$Purge
)
$ErrorActionPreference = 'Continue'

Write-Host "== Uninstalling Vigil ==" -ForegroundColor Cyan
Get-Process Vigil -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$beacon = Join-Path $Dest 'bin\beacon.exe'
$sa = @(); if ($SettingsPath -ne '') { $sa = @('--settings', $SettingsPath) }
if (Test-Path $beacon) {
    & $beacon --uninstall-hooks @sa
    & $beacon --uninstall-statusline @sa
} else {
    Write-Warning "beacon.exe not found at $beacon -- skipping hook/statusline removal (edit ~/.claude/settings.json manually if needed)."
}

Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'Vigil.lnk') -Force -ErrorAction SilentlyContinue

foreach ($sub in @('app', 'bin', 'sprites', 'sessions', 'usage')) {
    Remove-Item (Join-Path $Dest $sub) -Recurse -Force -ErrorAction SilentlyContinue
}

if ($Purge) {
    Remove-Item "$env:APPDATA\Vigil" -Recurse -Force -ErrorAction SilentlyContinue   # settings + memo
    Remove-Item $Dest -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "Purged settings and memo too."
} else {
    Write-Host "Kept settings + memo in %APPDATA%\Vigil (use -Purge to remove)."
}
Write-Host "== Done ==" -ForegroundColor Green
