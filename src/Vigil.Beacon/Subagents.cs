using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Vigil.Beacon;

/// <summary>
/// The subagent spool: one file per live subagent at
/// <c>%LOCALAPPDATA%\Vigil\subagents\&lt;agent_id&gt;.json</c>, linked to its parent by <c>SessionId</c>.
///
/// Captured payloads decide the shape here. SubagentStart is the only event that announces a child
/// (it carries <c>agent_id</c> + <c>agent_type</c> but no description); Stop and SubagentStop carry
/// <c>background_tasks</c>, an authoritative snapshot of what is still running, with the human-readable
/// <c>description</c>. So: create on Start, reconcile against the snapshot whenever one arrives. Stop
/// fires every turn, which reaps anything a lost SubagentStop would have leaked — no timer sweep needed.
///
/// Same invariants as the rest of the beacon: never throws, writes nothing to stdout/stderr.
/// </summary>
internal static class Subagents
{
    private static string Root()
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil", "subagents");
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>Ids come from the hook payload and become filenames — refuse anything path-shaped.</summary>
    private static bool IsSafeId(string? id) =>
        !string.IsNullOrEmpty(id) && id.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    public static void Write(string sessionId, HookInput? input)
    {
        try
        {
            if (!IsSafeId(input?.AgentId)) return;
            WriteFile(new SubagentOut
            {
                AgentId = input!.AgentId,
                SessionId = sessionId,
                AgentType = input.AgentType,
                Status = "running",
                StartedAt = DateTime.UtcNow.ToString("o"),
                Cwd = input.Cwd,
            });
        }
        catch { }
    }

    public static void Remove(string? agentId)
    {
        try
        {
            if (!IsSafeId(agentId)) return;
            File.Delete(Path.Combine(Root(), agentId + ".json"));
        }
        catch { }
    }

    public static void RemoveForSession(string sessionId)
    {
        try
        {
            foreach (var (path, rec) in Load())
                if (rec.SessionId == sessionId) TryDelete(path);
        }
        catch { }
    }

    /// <summary>
    /// Make this session's rows match <paramref name="tasks"/>: drop what is no longer running, and
    /// enrich (or recreate) what is. A null list means the event carried no snapshot — do nothing.
    /// An empty list is meaningful: nothing is running, so this session's rows all go.
    ///
    /// <paramref name="finishedId"/> is the subagent whose Stop we are handling. It must be excluded:
    /// a SubagentStop's own snapshot still lists it as "running", so adopting from that list would
    /// resurrect the row we just deleted.
    /// </summary>
    public static void Reconcile(string sessionId, List<BackgroundTask>? tasks, string? finishedId = null)
    {
        try
        {
            if (tasks is null) return;

            var live = new Dictionary<string, BackgroundTask>(StringComparer.Ordinal);
            foreach (var t in tasks)
                if (t.Type == "subagent" && IsSafeId(t.Id)) live[t.Id!] = t;
            if (finishedId is not null) live.Remove(finishedId);

            foreach (var (path, rec) in Load())
            {
                if (rec.SessionId != sessionId) continue;   // another session's children aren't ours to judge
                if (rec.AgentId is null || !live.TryGetValue(rec.AgentId, out var t)) { TryDelete(path); continue; }

                // Description only ever arrives here, so fold it in when we finally see it.
                rec.Description ??= t.Description;
                rec.AgentType ??= t.AgentType;
                rec.Status = t.Status ?? rec.Status;
                WriteFile(rec);
                live.Remove(rec.AgentId);
            }

            // Running but unknown to us — a SubagentStart we missed. Adopt it rather than stay blind.
            foreach (var t in live.Values)
                WriteFile(new SubagentOut
                {
                    AgentId = t.Id,
                    SessionId = sessionId,
                    AgentType = t.AgentType,
                    Description = t.Description,
                    Status = t.Status ?? "running",
                    StartedAt = DateTime.UtcNow.ToString("o"),
                });
        }
        catch { }
    }

    private static IEnumerable<(string Path, SubagentOut Rec)> Load()
    {
        string[] files;
        try { files = Directory.GetFiles(Root(), "*.json"); }
        catch { yield break; }

        foreach (string f in files)
        {
            SubagentOut? rec = null;
            try { rec = JsonSerializer.Deserialize(File.ReadAllBytes(f), BeaconJsonContext.Default.SubagentOut); }
            catch { /* partial write or garbage — a reconcile pass will overwrite or drop it */ }
            if (rec is not null) yield return (f, rec);
        }
    }

    private static void WriteFile(SubagentOut rec)
    {
        if (!IsSafeId(rec.AgentId)) return;
        string target = Path.Combine(Root(), rec.AgentId + ".json");
        string tmp = target + ".tmp";
        string json = JsonSerializer.Serialize(rec, BeaconJsonContext.Default.SubagentOut);
        File.WriteAllText(tmp, json, new UTF8Encoding(false));
        File.Move(tmp, target, overwrite: true);
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { }
    }
}
