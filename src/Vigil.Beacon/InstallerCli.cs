using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vigil.Beacon;

/// <summary>
/// Self-install commands the bundled beacon runs on a target machine. Edits ~/.claude/settings.json
/// through the mutable JSON DOM (so unrelated settings and other tools' hooks are preserved), and
/// manages a statusline wrapper that tees usage to Vigil before delegating to the user's original
/// statusline. All operations are idempotent and back up settings.json once.
/// </summary>
internal static class InstallerCli
{
    // event -> (async?, timeout seconds?). SessionEnd is blocking with a short timeout; the rest are async.
    // Subagent events feed the subagent tree; they are observational, so they stay async like the others.
    private static readonly (string Event, bool Async, int? Timeout)[] Events =
    {
        ("SessionStart", true, null),
        ("UserPromptSubmit", true, null),
        ("Notification", true, null),
        ("Stop", true, null),
        ("SubagentStart", true, null),
        ("SubagentStop", true, null),
        ("SessionEnd", false, 5),
    };

    private static readonly JsonDocumentOptions ParseOpts = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // ---- hooks ----

    public static int InstallHooks(string[] args)
    {
        try
        {
            string path = SettingsPath(args);
            JsonObject root = LoadOrNew(path);
            Backup(path);

            var hooks = GetOrAddObject(root, "hooks");
            string cmdBase = $"\"{BeaconPath()}\"";
            // --dump makes the installed hooks capture their raw stdin. For inspecting payload shapes
            // the docs leave open; not for normal use (it writes a file per event).
            string dump = Array.IndexOf(args, "--dump") >= 0 ? " --dump" : "";

            foreach (var (ev, async, timeout) in Events)
            {
                var arr = GetOrAddArray(hooks, ev);
                RemoveVigilHooks(arr);

                var hook = new JsonObject { ["type"] = "command", ["command"] = $"{cmdBase} --event {ev}{dump}" };
                if (timeout is int t) hook["timeout"] = t;
                if (async) hook["async"] = true;

                arr.Add(new JsonObject { ["hooks"] = new JsonArray(hook) });
            }

            Save(path, root);
            Console.WriteLine($"[hooks] installed {Events.Length} Vigil hooks{(dump.Length > 0 ? " (dump on)" : "")} -> {path}");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine("[hooks] install failed: " + e.Message); return 1; }
    }

    public static int UninstallHooks(string[] args)
    {
        try
        {
            string path = SettingsPath(args);
            if (!File.Exists(path)) { Console.WriteLine("[hooks] nothing to remove"); return 0; }

            JsonObject root = LoadOrNew(path);
            if (root["hooks"] is JsonObject hooks)
            {
                foreach (var (ev, _, _) in Events)
                    if (hooks[ev] is JsonArray arr) RemoveVigilHooks(arr);
            }
            Save(path, root);
            Console.WriteLine("[hooks] removed Vigil hooks");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine("[hooks] uninstall failed: " + e.Message); return 1; }
    }

    /// <summary>Drop any Vigil beacon hook entries from an event's groups; delete groups left empty.</summary>
    private static void RemoveVigilHooks(JsonArray eventGroups)
    {
        for (int g = eventGroups.Count - 1; g >= 0; g--)
        {
            if (eventGroups[g] is not JsonObject group || group["hooks"] is not JsonArray hookList)
                continue;

            for (int h = hookList.Count - 1; h >= 0; h--)
                if (hookList[h] is JsonObject ho && IsVigilCommand(ho["command"]?.GetValue<string>()))
                    hookList.RemoveAt(h);

            if (hookList.Count == 0)
                eventGroups.RemoveAt(g);
        }
    }

    private static bool IsVigilCommand(string? cmd)
    {
        if (string.IsNullOrEmpty(cmd)) return false;
        string norm = cmd.Replace('\\', '/').ToLowerInvariant();
        return norm.Contains("vigil/bin/beacon");
    }

    // ---- statusline ----

    public static int InstallStatusline(string[] args)
    {
        try
        {
            string path = SettingsPath(args);
            string claudeDir = Path.GetDirectoryName(Path.GetFullPath(path))!;
            string wrapPath = Path.Combine(claudeDir, "vigil-statusline-wrap.sh");

            JsonObject root = LoadOrNew(path);
            Backup(path);

            string? current = (root["statusLine"] as JsonObject)?["command"]?.GetValue<string>();

            // Preserve the true original across re-installs.
            string? original = current;
            if (current is not null && current.Contains("vigil-statusline-wrap"))
                original = ReadWrapOriginal(wrapPath);

            WriteWrapper(wrapPath, original);

            root["statusLine"] = new JsonObject
            {
                ["type"] = "command",
                ["command"] = "bash ~/.claude/vigil-statusline-wrap.sh",
            };
            Save(path, root);

            Console.WriteLine(original is { Length: > 0 }
                ? $"[statusline] wrapped your statusline (delegates to: {original})"
                : "[statusline] installed a minimal statusline with Vigil usage tee");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine("[statusline] install failed: " + e.Message); return 1; }
    }

    public static int UninstallStatusline(string[] args)
    {
        try
        {
            string path = SettingsPath(args);
            string claudeDir = Path.GetDirectoryName(Path.GetFullPath(path))!;
            string wrapPath = Path.Combine(claudeDir, "vigil-statusline-wrap.sh");

            JsonObject root = LoadOrNew(path);
            string? current = (root["statusLine"] as JsonObject)?["command"]?.GetValue<string>();

            if (current is not null && current.Contains("vigil-statusline-wrap"))
            {
                string? original = ReadWrapOriginal(wrapPath);
                if (original is { Length: > 0 })
                    root["statusLine"] = new JsonObject { ["type"] = "command", ["command"] = original };
                else
                    root.Remove("statusLine");
                Save(path, root);
            }

            try { if (File.Exists(wrapPath)) File.Delete(wrapPath); } catch { }
            Console.WriteLine("[statusline] restored original statusline");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine("[statusline] uninstall failed: " + e.Message); return 1; }
    }

    private static void WriteWrapper(string wrapPath, string? original)
    {
        string b64 = original is null ? "" : Convert.ToBase64String(Encoding.UTF8.GetBytes(original));
        string delegateLine = string.IsNullOrEmpty(original)
            ? "printf 'Claude Code\\n'"
            : $"printf '%s' \"$input\" | {original}";

        var sb = new StringBuilder();
        sb.Append("#!/bin/sh\n");
        sb.Append("# Vigil statusline wrapper (auto-generated by beacon --install-statusline).\n");
        sb.Append("# Tees the statusline payload to Vigil (5h/7d budget + context), then runs your original statusline.\n");
        sb.Append("# Remove with: beacon --uninstall-statusline\n");
        sb.Append($"# vigil-original-b64: {b64}\n");
        sb.Append("input=$(cat)\n");
        sb.Append("vb=\"$LOCALAPPDATA/Vigil/bin/beacon.exe\"\n");
        sb.Append("if [ -x \"$vb\" ]; then\n");
        sb.Append("  printf '%s' \"$input\" | \"$vb\" --statusline >/dev/null 2>&1 &\n");
        sb.Append("fi\n");
        sb.Append(delegateLine).Append('\n');

        Directory.CreateDirectory(Path.GetDirectoryName(wrapPath)!);
        File.WriteAllText(wrapPath, sb.ToString(), new UTF8Encoding(false));
    }

    private static string? ReadWrapOriginal(string wrapPath)
    {
        try
        {
            foreach (var line in File.ReadAllLines(wrapPath))
            {
                const string marker = "# vigil-original-b64:";
                if (line.StartsWith(marker))
                {
                    string b64 = line[marker.Length..].Trim();
                    return b64.Length == 0 ? null : Encoding.UTF8.GetString(Convert.FromBase64String(b64));
                }
            }
        }
        catch { }
        return null;
    }

    // ---- shared helpers ----

    private static string SettingsPath(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "--settings") return args[i + 1];
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "settings.json");
    }

    private static string BeaconPath() =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).Replace('\\', '/')
        + "/Vigil/bin/beacon.exe";

    private static JsonObject LoadOrNew(string path)
    {
        if (!File.Exists(path)) return new JsonObject();
        string text = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(text)) return new JsonObject();
        return JsonNode.Parse(text, documentOptions: ParseOpts) as JsonObject
               ?? throw new InvalidDataException("settings.json is not a JSON object");
    }

    private static void Backup(string path)
    {
        try
        {
            string bak = path + ".bak-vigil";
            if (File.Exists(path) && !File.Exists(bak)) File.Copy(path, bak);
        }
        catch { }
    }

    private static void Save(string path, JsonObject root)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, json, new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }

    private static JsonObject GetOrAddObject(JsonObject parent, string key)
    {
        if (parent[key] is JsonObject o) return o;
        var created = new JsonObject();
        parent[key] = created;
        return created;
    }

    private static JsonArray GetOrAddArray(JsonObject parent, string key)
    {
        if (parent[key] is JsonArray a) return a;
        var created = new JsonArray();
        parent[key] = created;
        return created;
    }
}
