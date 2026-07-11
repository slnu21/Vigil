# Vigil portable installer -- run on the TARGET machine.
# The bundle is self-contained (no .NET runtime required on the target).
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File install.ps1
#     [-NoStatusline]   skip the 5h/7d budget statusline tee
#     [-NoLaunch]       do not start Vigil after installing
#     [-AutoStart]      add a login-time startup shortcut
#
# ASCII-only (avoids the PS 5.1 BOM pitfall for .ps1 files).
param(
    [string]$Dest = (Join-Path $env:LOCALAPPDATA 'Vigil'),
    [string]$SettingsPath = '',   # advanced/testing: override ~/.claude/settings.json target
    [switch]$NoStatusline,
    [switch]$NoLaunch,
    [switch]$AutoStart
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

Write-Host "== Installing Vigil ==" -ForegroundColor Cyan
Write-Host "Target: $Dest"

# 0. sanity: this must run from the extracted bundle
foreach ($p in @('app\Vigil.exe', 'beacon.exe', 'sprites')) {
    if (-not (Test-Path (Join-Path $root $p))) {
        throw "Bundle incomplete: missing '$p'. Run install.ps1 from inside the extracted Vigil-portable folder."
    }
}
if (-not (Test-Path (Join-Path $env:USERPROFILE '.claude'))) {
    Write-Warning "~/.claude not found -- is Claude Code installed on this machine? Continuing (hooks dir will be created)."
}

# 1. app (clean copy; stop a running instance first)
$appDir = Join-Path $Dest 'app'
Get-Process Vigil -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400
if (Test-Path $appDir) { Remove-Item $appDir -Recurse -Force }
New-Item -ItemType Directory -Force $appDir | Out-Null
Copy-Item (Join-Path $root 'app\*') $appDir -Recurse -Force
Write-Host "  app     -> $appDir"

# 2. beacon
$binDir = Join-Path $Dest 'bin'
New-Item -ItemType Directory -Force $binDir | Out-Null
Copy-Item (Join-Path $root 'beacon.exe') (Join-Path $binDir 'beacon.exe') -Force
Write-Host "  beacon  -> $binDir\beacon.exe"

# 3. sprites
$sprDir = Join-Path $Dest 'sprites'
New-Item -ItemType Directory -Force $sprDir | Out-Null
Copy-Item (Join-Path $root 'sprites\*') $sprDir -Force
Write-Host "  sprites -> $sprDir"

$beacon = Join-Path $binDir 'beacon.exe'
$sa = @(); if ($SettingsPath -ne '') { $sa = @('--settings', $SettingsPath) }

# 4. hooks (merged into ~/.claude/settings.json, preserving other tools' hooks)
& $beacon --install-hooks @sa
if ($LASTEXITCODE -ne 0) { Write-Warning "hook install returned exit $LASTEXITCODE" }

# 5. statusline tee (5h/7d budget) unless opted out
if (-not $NoStatusline) {
    & $beacon --install-statusline @sa
    if ($LASTEXITCODE -ne 0) { Write-Warning "statusline install returned exit $LASTEXITCODE" }
} else {
    Write-Host "  (skipped statusline tee; 5h/7d budget will stay hidden)"
}

# 6. optional autostart
if ($AutoStart) {
    $lnk = Join-Path ([Environment]::GetFolderPath('Startup')) 'Vigil.lnk'
    $ws = New-Object -ComObject WScript.Shell
    $sc = $ws.CreateShortcut($lnk)
    $sc.TargetPath = Join-Path $appDir 'Vigil.exe'
    $sc.WorkingDirectory = $appDir
    $sc.Save()
    Write-Host "  autostart -> $lnk"
}

Write-Host "== Done ==" -ForegroundColor Green
Write-Host "Restart or interact with a Claude Code session so hooks/statusline take effect."
if (-not $NoLaunch) { Start-Process (Join-Path $appDir 'Vigil.exe') }
