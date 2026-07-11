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
        try { Run(args); }
        catch { /* fail-soft: never disrupt the session */ }
        return 0;
    }

    private static void Run(string[] args)
    {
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

    private static HookInput? ReadInput()
    {
        try
        {
            using var stdin = Console.OpenStandardInput();
            using var mem = new MemoryStream();
            stdin.CopyTo(mem);
            byte[] bytes = mem.ToArray();
            if (bytes.Length == 0) return null;

            // strip a UTF-8 BOM if present
            int start = (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) ? 3 : 0;
            var span = new ReadOnlySpan<byte>(bytes, start, bytes.Length - start);
            return JsonSerializer.Deserialize(span, BeaconJsonContext.Default.HookInput);
        }
        catch { return null; }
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
