using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Vigil.Sessions;

/// <summary>
/// Reads only the tail of a session transcript (.jsonl) and extracts the latest title, git
/// branch, and context usage. Never parses the whole file — sessions can be megabytes.
/// </summary>
public static class TranscriptReader
{
    private const int TailBytes = 64 * 1024;

    public static TranscriptInfo? Read(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            long len = new FileInfo(path).Length;
            bool seeked = len > TailBytes;

            string content;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (seeked) fs.Seek(len - TailBytes, SeekOrigin.Begin);
                using var sr = new StreamReader(fs, Encoding.UTF8);
                content = sr.ReadToEnd();
            }

            var lines = content.Split('\n');
            int firstUsable = seeked ? 1 : 0;   // a seeked read may start mid-line; drop it

            string? title = null, branch = null, model = null;
            long ctxTokens = 0;
            bool gotUsage = false;

            for (int i = lines.Length - 1; i >= firstUsable; i--)
            {
                var line = lines[i].AsSpan().Trim();
                if (line.Length == 0 || line[0] != '{') continue;

                JsonDocument doc;
                try { doc = JsonDocument.Parse(line.ToString()); }
                catch { continue; }

                using (doc)
                {
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object) continue;

                    string? type = root.TryGetProperty("type", out var t) ? t.GetString() : null;

                    if (branch is null && root.TryGetProperty("gitBranch", out var gb))
                        branch = gb.GetString();

                    if (title is null && type == "ai-title" && root.TryGetProperty("aiTitle", out var at))
                        title = at.GetString();

                    if (!gotUsage && type == "assistant" && root.TryGetProperty("message", out var msg)
                        && msg.ValueKind == JsonValueKind.Object)
                    {
                        if (msg.TryGetProperty("model", out var m)) model = m.GetString();
                        if (msg.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object)
                        {
                            long input = GetLong(u, "input_tokens")
                                       + GetLong(u, "cache_read_input_tokens")
                                       + GetLong(u, "cache_creation_input_tokens");
                            if (input > 0) { ctxTokens = input; gotUsage = true; }
                        }
                    }

                    if (gotUsage && title is not null && branch is not null) break;
                }
            }

            if (!gotUsage && title is null && branch is null) return null;

            double? frac = null;
            if (gotUsage)
            {
                // The transcript's model field never carries the "[1m]" marker and there's no
                // window-size field, so infer it: exceeding the 200k default means a 1M-context
                // session. Approximate by design (see plan) — the exact number lives in the
                // statusline, which we deliberately don't depend on.
                double window = ctxTokens > 200_000 ? 1_000_000 : 200_000;
                frac = Math.Clamp(ctxTokens / window, 0, 1);
            }
            return new TranscriptInfo(title, branch, ctxTokens, model, frac);
        }
        catch { return null; }
    }

    private static long GetLong(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;
}
