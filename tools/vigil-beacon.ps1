# Vigil prototype spooler (Phase 2). ASCII-only by design.
#
# Contract: read the hook JSON from stdin, map the event to a session status, and overwrite
# %LOCALAPPDATA%\Vigil\sessions\<session_id>.json (or delete it on SessionEnd). This script
# MUST write nothing to stdout/stderr and MUST always exit 0 — SessionStart/UserPromptSubmit
# stdout is injected into the model, and Stop stdout can force Claude to keep working.
#
# It is deliberately interpreted (no build) so the spool contract can be iterated in minutes.
# The real beacon (NativeAOT) replaces it in Phase 4 and adds fast owner-PID capture.
param([string]$Event = "")

$ErrorActionPreference = 'Stop'
try {
    $root     = Join-Path $env:LOCALAPPDATA 'Vigil'
    $sessDir  = Join-Path $root 'sessions'
    $diagPath = Join-Path $root 'diag.log'
    New-Item -ItemType Directory -Force -Path $sessDir | Out-Null

    # ---- read hook JSON from stdin (UTF-8, tolerate a BOM) ----
    $raw = ''
    try {
        $stdin = [Console]::OpenStandardInput()
        $mem = New-Object System.IO.MemoryStream
        $stdin.CopyTo($mem)
        $raw = [System.Text.Encoding]::UTF8.GetString($mem.ToArray())
        if ($raw.Length -gt 0 -and $raw[0] -eq [char]0xFEFF) { $raw = $raw.Substring(1) }
    } catch { $raw = '' }

    $data = $null
    if ($raw.Trim().Length -gt 0) {
        try { $data = $raw | ConvertFrom-Json } catch { $data = $null }
    }

    function Field($name) { if ($data -and $data.PSObject.Properties[$name]) { return $data.$name } return $null }

    $sessionId = Field 'session_id'
    if (-not $sessionId) { $sessionId = $env:CLAUDE_CODE_SESSION_ID }

    # ---- diagnostic: capture ancestry + CLAUDE_* env for the first ~60 lines only ----
    $doDiag = $true
    if (Test-Path $diagPath) {
        try { if ((Get-Content $diagPath -ErrorAction SilentlyContinue).Count -ge 60) { $doDiag = $false } } catch {}
    }
    if ($doDiag) {
        $chain = @()
        $walk = $PID
        for ($i = 0; $i -lt 12 -and $walk -gt 0; $i++) {
            $p = Get-CimInstance Win32_Process -Filter "ProcessId=$walk" -ErrorAction SilentlyContinue
            if (-not $p) { break }
            $chain += ('{0}({1})' -f $p.Name, $p.ProcessId)
            if ($p.Name -eq 'claude.exe') { break }
            $walk = [int]$p.ParentProcessId
        }
        $claudeEnv = (Get-ChildItem Env: -ErrorAction SilentlyContinue | Where-Object { $_.Name -like 'CLAUDE*' } | ForEach-Object { $_.Name }) -join ','
        $line = ('{0}  ev={1,-16} sid={2}  self={3}  stdin={4}  chain={5}  env={6}' -f `
            (Get-Date -Format 'HH:mm:ss.fff'), $Event, $sessionId, $PID, ($raw.Trim().Length -gt 0), ($chain -join ' <- '), $claudeEnv)
        Add-Content -Path $diagPath -Value $line -Encoding Ascii
    }

    if (-not $sessionId) { exit 0 }   # nothing to key on
    $target = Join-Path $sessDir ($sessionId + '.json')

    # ---- SessionEnd: remove the spool file ----
    if ($Event -eq 'SessionEnd') {
        if (Test-Path $target) { Remove-Item $target -Force -ErrorAction SilentlyContinue }
        exit 0
    }

    # ---- map event -> status ----
    $status = switch ($Event) {
        'SessionStart'     { 'idle' }
        'UserPromptSubmit' { 'working' }
        'Stop'             { 'awaiting_input' }
        'Notification'     {
            $nt = Field 'notification_type'
            if ($nt -eq 'permission_prompt') { 'awaiting_permission' } else { 'idle' }
        }
        default            { 'idle' }
    }

    $toolName = Field 'tool_name'
    $toolInput = Field 'tool_input'
    $toolDetail = $null
    if ($toolInput) {
        if ($toolInput.PSObject.Properties['command'])   { $toolDetail = $toolInput.command }
        elseif ($toolInput.PSObject.Properties['file_path']) { $toolDetail = $toolInput.file_path }
    }

    $obj = [ordered]@{
        sessionId      = $sessionId
        status         = $status
        statusSince    = (Get-Date).ToUniversalTime().ToString('o')
        event          = $Event
        cwd            = Field 'cwd'
        transcriptPath = Field 'transcript_path'
        message        = Field 'message'
        toolName       = $toolName
        toolDetail     = $toolDetail
    }
    $json = $obj | ConvertTo-Json -Compress

    # ---- atomic-ish overwrite: temp write + move ----
    $tmp = $target + '.tmp'
    [System.IO.File]::WriteAllText($tmp, $json, (New-Object System.Text.UTF8Encoding $false))
    Move-Item -Path $tmp -Destination $target -Force
}
catch {
    # Fail-soft: a spooler bug must never disrupt the session. Swallow and exit clean.
}
exit 0
