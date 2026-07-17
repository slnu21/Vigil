using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Vigil.Beacon;

/// <summary>
/// The compiled hook beacon. Reads the hook JSON from stdin, maps the event to a session
/// status, records the owning claude.exe ancestor (PID + creation time) for liveness, and
/// overwrites <c>%LOCALAPPDATA%\Vigil\sessions\&lt;id&gt;.json</c> — or deletes it on SessionEnd.
///
/// Invariants: writes NOTHING to stdout/stderr and always exits 0. SessionStart/UserPromptSubmit
/// stdout is injected into the model, and Stop stdout can force Claude to keep working.
///
/// Usage: <c>beacon --event &lt;SessionStart|UserPromptSubmit|Notification|Stop|SessionEnd&gt;</c>
///
/// Add <c>--dump</c> to also write the raw stdin bytes to <c>%LOCALAPPDATA%\Vigil\dump\</c> before
/// parsing. The hook payload shape is only partly documented (<c>agent_id</c> is "present only when
/// the hook fires inside a subagent", and nothing says whether a subagent event's <c>session_id</c>
/// is the parent's), so capture the real thing instead of guessing.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        // Installer commands report status and exit codes (not part of the silent hook path).
        switch (args.Length > 0 ? args[0] : "")
        {
            case "--install-hooks": return InstallerCli.InstallHooks(args);
            case "--uninstall-hooks": return InstallerCli.UninstallHooks(args);
            case "--install-statusline": return InstallerCli.InstallStatusline(args);
            case "--uninstall-statusline": return InstallerCli.UninstallStatusline(args);
        }

        try { Run(args); }
        catch { /* fail-soft: never disrupt the session */ }
        return 0;
    }

    private static void Run(string[] args)
    {
        if (Array.IndexOf(args, "--statusline") >= 0) { RunStatusline(); return; }

        string ev = ParseEvent(args);

        string root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil", "sessions");
        Directory.CreateDirectory(root);

        byte[] raw = ReadStdinBytes();
        if (Array.IndexOf(args, "--dump") >= 0) DumpRaw(ev, raw);

        HookInput? input = ParseHookInput(raw);
        string? sessionId = input?.SessionId;
        if (string.IsNullOrEmpty(sessionId))
            sessionId = Environment.GetEnvironmentVariable("CLAUDE_CODE_SESSION_ID");
        if (string.IsNullOrEmpty(sessionId)) return;

        string target = Path.Combine(root, sessionId + ".json");

        if (ev == "SessionEnd")
        {
            try { File.Delete(target); } catch { }
            Subagents.RemoveForSession(sessionId);
            return;
        }

        // Subagent lifecycle. SubagentStart is the only event that announces a child; SubagentStop and
        // Stop carry background_tasks, an authoritative snapshot we reconcile against so a lost Stop
        // can't leak a row (Stop fires every turn, so the set self-heals without a timer sweep).
        if (ev == "SubagentStart")
        {
            Subagents.Write(sessionId, input);
            return;
        }
        if (ev == "SubagentStop")
        {
            Subagents.Remove(input?.AgentId);                                        // also covers a null snapshot
            Subagents.Reconcile(sessionId, input?.BackgroundTasks, input?.AgentId);  // must not re-adopt it
            return;
        }
        if (ev == "Stop")
            Subagents.Reconcile(sessionId, input?.BackgroundTasks);

        string? status = MapStatus(ev, input?.NotificationType);
        // No status change (e.g. auth_success, or a notification_type we don't model): leave the spool
        // alone rather than overwrite it. This is what keeps a Stop's "awaiting_input" from being
        // silently demoted by a later idle notification.
        if (status is null) return;

        var (pid, created) = BeaconNative.FindClaudeAncestor();

        var outObj = new SpoolOut
        {
            SessionId = sessionId,
            Status = status,
            StatusSince = DateTime.UtcNow.ToString("o"),
            Event = ev,
            Cwd = input?.Cwd,
            TranscriptPath = input?.TranscriptPath,
            Message = input?.Message,
            ToolName = input?.ToolName,
            ToolDetail = input?.ToolInput?.Command ?? input?.ToolInput?.FilePath,
            ClaudePid = pid > 0 ? pid : null,
            ClaudeStartedAt = created != 0 ? created.ToString() : null,
        };

        string json = JsonSerializer.Serialize(outObj, BeaconJsonContext.Default.SpoolOut);

        string tmp = target + ".tmp";
        File.WriteAllText(tmp, json, new UTF8Encoding(false));
        File.Move(tmp, target, overwrite: true);
    }

    private static string ParseEvent(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--event" && i + 1 < args.Length) return args[i + 1];
        }
        foreach (var a in args)
            if (!a.StartsWith('-')) return a;
        return "";
    }

    /// <summary>
    /// Statusline path: parse the statusline JSON (session context + account rate limits) and
    /// spool it to <c>%LOCALAPPDATA%\Vigil\usage\&lt;id&gt;.json</c>. Same invariants as the hook path
    /// (no stdout/stderr, always exits 0). Runs the ancestor walk NOT needed here.
    /// </summary>
    private static void RunStatusline()
    {
        StatuslineInput? input = ReadStatuslineInput();
        if (input is null) return;

        string sessionId = input.SessionId
            ?? Environment.GetEnvironmentVariable("CLAUDE_CODE_SESSION_ID")
            ?? "";
        string fileKey = sessionId.Length > 0 ? sessionId : "_account";

        var outObj = new UsageOut
        {
            SessionId = sessionId.Length > 0 ? sessionId : null,
            Ts = DateTime.UtcNow.ToString("o"),
            Context = input.ContextWindow is { } cw ? new UsageContextOut
            {
                UsedPercentage = cw.UsedPercentage,
                TotalInputTokens = cw.TotalInputTokens,
                TotalOutputTokens = cw.TotalOutputTokens,
                ContextWindowSize = cw.ContextWindowSize,
            } : null,
            FiveHour = ToWindow(input.RateLimits?.FiveHour),
            SevenDay = ToWindow(input.RateLimits?.SevenDay),
        };

        // Nothing usable from this render — don't churn the file.
        if (outObj.Context?.UsedPercentage is null && outObj.FiveHour is null && outObj.SevenDay is null)
            return;

        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil", "usage");
        Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(outObj, BeaconJsonContext.Default.UsageOut);
        string target = Path.Combine(dir, fileKey + ".json");
        string tmp = target + ".tmp";
        File.WriteAllText(tmp, json, new UTF8Encoding(false));
        File.Move(tmp, target, overwrite: true);
    }

    private static UsageWindowOut? ToWindow(SlRateWindow? w) =>
        w?.UsedPercentage is null ? null
            : new UsageWindowOut
            {
                UsedPercentage = w.UsedPercentage,
                // Normalize the Unix-seconds reset time to an ISO string the board can parse.
                ResetsAt = w.ResetsAt is long s ? DateTimeOffset.FromUnixTimeSeconds(s).ToString("o") : null,
            };

    private static HookInput? ParseHookInput(byte[] bytes)
    {
        if (bytes.Length == 0) return null;
        try { return JsonSerializer.Deserialize(StripBom(bytes), BeaconJsonContext.Default.HookInput); }
        catch { return null; }
    }

    /// <summary>
    /// Capture the raw stdin for inspection. Filename sorts chronologically and carries the event so a
    /// dump directory reads as a session timeline. Same invariants as the hook path (silent, never throws).
    /// </summary>
    private static void DumpRaw(string ev, byte[] bytes)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil", "dump");
            Directory.CreateDirectory(dir);
            string name = $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{(ev.Length > 0 ? ev : "unknown")}.json";
            File.WriteAllBytes(Path.Combine(dir, name), bytes);
        }
        catch { }
    }

    private static StatuslineInput? ReadStatuslineInput()
    {
        byte[] bytes = ReadStdinBytes();
        if (bytes.Length == 0) return null;
        try { return JsonSerializer.Deserialize(StripBom(bytes), BeaconJsonContext.Default.StatuslineInput); }
        catch { return null; }
    }

    private static byte[] ReadStdinBytes()
    {
        try
        {
            using var stdin = Console.OpenStandardInput();
            using var mem = new MemoryStream();
            stdin.CopyTo(mem);
            return mem.ToArray();
        }
        catch { return Array.Empty<byte>(); }
    }

    /// <summary>Strip a leading UTF-8 BOM if present.</summary>
    private static ReadOnlySpan<byte> StripBom(byte[] bytes)
    {
        int start = (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) ? 3 : 0;
        return new ReadOnlySpan<byte>(bytes, start, bytes.Length - start);
    }

    /// <summary>
    /// Event -> session status, or null for "this event doesn't change the status" (caller skips the write).
    ///
    /// The null cases matter: Notification carries eight documented types and only some are transitions.
    /// The previous mapping collapsed every non-permission_prompt type to "idle", so the idle notification
    /// that follows a Stop by ~a minute silently demoted "awaiting_input" -> "idle" and the card stopped
    /// asking for attention. Anything unmodelled (including types added later) now leaves the spool alone.
    /// </summary>
    private static string? MapStatus(string ev, string? notificationType) => ev switch
    {
        "SessionStart" => "idle",
        "UserPromptSubmit" => "working",
        "Stop" => "awaiting_input",
        "Notification" => notificationType switch
        {
            "permission_prompt" => "awaiting_permission",
            "elicitation_dialog" => "awaiting_permission",  // blocks on a user response, same as a permission ask
            "idle_prompt" => "awaiting_input",              // still the user's turn, not idle
            "agent_needs_input" => "awaiting_input",
            "agent_completed" => "awaiting_input",          // result is waiting on the user
            _ => null,                                      // auth_success, elicitation_complete/response, unknown
        },
        _ => null,
    };
}
