using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Vigil.Infrastructure;
using Vigil.Sessions;
using Vigil.Theme;

namespace Vigil.Ui;

/// <summary>
/// The docked dashboard panel. Reconciles session cards from the spool directory (live via
/// <see cref="SpoolWatcher"/>) and ticks elapsed times once a second. Theme colours come from
/// <see cref="Palette"/> via DynamicResource, so this code-behind only handles data + lifetime.
/// </summary>
public partial class BoardWindow : Window
{
    private static readonly string SpoolDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil", "sessions");

    private readonly ThemeService _theme;
    private readonly BoardViewModel _vm = new();
    private readonly SpoolWatcher _watcher;
    private readonly DispatcherTimer _tick;
    private readonly DispatcherTimer _sweep;
    private readonly DispatcherTimer _transcript;

    /// <summary>How long a dead session's card lingers before it is reaped.</summary>
    private static readonly TimeSpan DeadGrace = TimeSpan.FromSeconds(15);

    /// <summary>Set by <see cref="App"/> before the window is shown; backs the ⚙ monitor picker.</summary>
    internal DockController? Dock { get; set; }

    public BoardWindow(ThemeService theme)
    {
        _theme = theme;
        InitializeComponent();
        DataContext = _vm;

        _watcher = new SpoolWatcher(SpoolDir);
        _watcher.Changed += OnSpoolChanged;

        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => _vm.TickElapsed();

        _sweep = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _sweep.Tick += (_, _) => SweepLiveness();

        _transcript = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _transcript.Tick += (_, _) => RefreshTranscripts();

        Loaded += (_, _) =>
        {
            _watcher.Start();
            _tick.Start();
            _sweep.Start();
            _transcript.Start();
        };
        Closed += (_, _) =>
        {
            _tick.Stop();
            _sweep.Stop();
            _transcript.Stop();
            _watcher.Dispose();
        };
    }

    private void OnSpoolChanged()
    {
        // FileSystemWatcher/rescan fire off the UI thread; marshal the reconcile.
        var snapshot = _watcher.Snapshot();
        Dispatcher.BeginInvoke(() => _vm.Reconcile(snapshot));
    }

    /// <summary>
    /// Reap sessions whose owning claude.exe has exited without a clean SessionEnd (terminal
    /// force-closed). Mark dead first so the card shows the state, then remove after a grace.
    /// </summary>
    private void SweepLiveness()
    {
        var now = DateTimeOffset.UtcNow;
        bool changed = false;
        var reap = new List<string>();

        foreach (var s in _vm.Sessions)
        {
            if (s.ClaudePid is not int pid) continue;   // legacy spool without a PID: can't verify
            if (Liveness.IsOwnerAlive(pid, s.ClaudeStartedAt)) continue;

            if (s.Status != SessionStatus.Dead)
            {
                s.MarkDead();
                changed = true;
            }
            else if (now - s.StatusSince > DeadGrace)
            {
                reap.Add(s.SessionId);
            }
        }

        foreach (var id in reap)
        {
            try { File.Delete(Path.Combine(SpoolDir, id + ".json")); } catch { /* best effort */ }
            changed = true;
        }

        if (changed) _vm.Reconcile(_watcher.Snapshot());
    }

    /// <summary>
    /// Read each session's transcript tail off the UI thread (parsing can touch a large file),
    /// throttled so a file is only re-parsed when its mtime changed, then marshal the updates.
    /// </summary>
    private void RefreshTranscripts()
    {
        var items = _vm.Sessions
            .Where(s => !string.IsNullOrEmpty(s.TranscriptPath))
            .Select(s => (Model: s, Path: s.TranscriptPath!, s.LastTranscriptMtime))
            .ToList();
        if (items.Count == 0) return;

        Task.Run(() =>
        {
            foreach (var (model, path, lastMtime) in items)
            {
                try
                {
                    var mtime = File.GetLastWriteTimeUtc(path);
                    if (mtime <= lastMtime) continue;

                    var info = TranscriptReader.Read(path);
                    if (info is TranscriptInfo ti)
                        Dispatcher.BeginInvoke(() => model.ApplyTranscript(ti, mtime));
                }
                catch { /* skip this file this round */ }
            }
        });
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void GearBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Dock is null) return;

        var menu = new ContextMenu { PlacementTarget = GearBtn, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var choice in Dock.Choices())
        {
            var item = new MenuItem { Header = choice.Label, IsChecked = choice.IsCurrent, IsCheckable = true };
            string device = choice.DeviceName;
            item.Click += (_, _) => Dock.Select(device);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}

