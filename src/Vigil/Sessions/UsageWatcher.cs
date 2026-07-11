using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace Vigil.Sessions;

/// <summary>
/// Watches <c>%LOCALAPPDATA%\Vigil\usage\*.json</c> and raises <see cref="Changed"/> whenever the
/// set may have changed. Same shape as <see cref="SpoolWatcher"/> (debounced FSW + periodic rescan,
/// lock-tolerant reads) but yields <see cref="UsageRecord"/>s. The usage dir may not exist until a
/// statusline first renders, so a missing dir is treated as "empty", not an error.
/// </summary>
public sealed class UsageWatcher : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _dir;
    private readonly FileSystemWatcher _fsw;
    private readonly Timer _debounce;
    private readonly Timer _rescan;
    private bool _disposed;

    /// <summary>Raised (on a threadpool thread) when the usage set may have changed.</summary>
    public event Action? Changed;

    public UsageWatcher(string dir)
    {
        _dir = dir;
        Directory.CreateDirectory(_dir);

        _fsw = new FileSystemWatcher(_dir, "*.json")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            IncludeSubdirectories = false,
            EnableRaisingEvents = false,
        };
        _fsw.Created += OnFsEvent;
        _fsw.Changed += OnFsEvent;
        _fsw.Deleted += OnFsEvent;
        _fsw.Renamed += OnFsEvent;

        _debounce = new Timer(_ => Changed?.Invoke(), null, Timeout.Infinite, Timeout.Infinite);
        _rescan = new Timer(_ => Changed?.Invoke(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        _fsw.EnableRaisingEvents = true;
        _rescan.Change(TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(15));
        Changed?.Invoke();   // initial load
    }

    private void OnFsEvent(object sender, FileSystemEventArgs e) =>
        _debounce.Change(200, Timeout.Infinite);   // coalesce bursts

    /// <summary>Reads every usage file into a record list, skipping unreadable/partial files.</summary>
    public List<UsageRecord> Snapshot()
    {
        var list = new List<UsageRecord>();
        string[] files;
        try { files = Directory.GetFiles(_dir, "*.json"); }
        catch { return list; }

        foreach (var f in files)
        {
            var rec = TryRead(f);
            if (rec is not null) list.Add(rec);
        }
        return list;
    }

    private static UsageRecord? TryRead(string path)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                return JsonSerializer.Deserialize<UsageRecord>(fs, JsonOptions);
            }
            catch (IOException) { Thread.Sleep(20); }        // mid-write; retry
            catch (JsonException) { return null; }           // partial/garbage; skip
            catch { return null; }
        }
        return null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _fsw.EnableRaisingEvents = false;
        _fsw.Dispose();
        _debounce.Dispose();
        _rescan.Dispose();
    }
}
