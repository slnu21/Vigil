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

        HookInput? input = ReadInput();
        string? sessionId = input?.SessionId;
        if (string.IsNullOrEmpty(sessionId))
            sessionId = Environment.GetEnvironmentVariable("CLAUDE_CODE_SESSION_ID");
        if (string.IsNullOrEmpty(sessionId)) return;

        string target = Path.Combine(root, sessionId + ".json");

        if (ev == "SessionEnd")
        {
            try { File.Delete(target); } catch { }
            return;
        }

        var (pid, created) = BeaconNative.FindClaudeAncestor();

        var outObj = new SpoolOut
        {
            SessionId = sessionId,
            Status = MapStatus(ev, input?.NotificationType),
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

    private static HookInput? ReadInput()
    {
        byte[] bytes = ReadStdinBytes();
        if (bytes.Length == 0) return null;
        try { return JsonSerializer.Deserialize(StripBom(bytes), BeaconJsonContext.Default.HookInput); }
        catch { return null; }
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

    private static string MapStatus(string ev, string? notificationType) => ev switch
    {
        "SessionStart" => "idle",
        "UserPromptSubmit" => "working",
        "Stop" => "awaiting_input",
        "Notification" => notificationType == "permission_prompt" ? "awaiting_permission" : "idle",
        _ => "idle",
    };
}
