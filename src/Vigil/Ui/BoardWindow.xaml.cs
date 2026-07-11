using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Vigil.Infrastructure;
using Vigil.Sessions;
using Vigil.Theme;

namespace Vigil.Ui;

/// <summary>
/// The docked dashboard. A slim always-visible rail reserves the work area; hovering the rail
/// slides the full card stack out as a left overlay (which reserves nothing, so windows don't
/// reflow). A new session needing attention auto-peeks the flyout briefly.
/// </summary>
public partial class BoardWindow : Window
{
    private static readonly string SpoolDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil", "sessions");

    private static readonly string UsageDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil", "usage");

    private static readonly TimeSpan DeadGrace = TimeSpan.FromSeconds(15);

    private readonly ThemeService _theme;
    private readonly BoardViewModel _vm = new();
    private readonly SpoolWatcher _watcher;
    private readonly UsageWatcher _usage;
    private readonly MemoStore _memo = new();
    private readonly DispatcherTimer _tick;
    private readonly DispatcherTimer _sweep;
    private readonly DispatcherTimer _transcript;
    private readonly DispatcherTimer _hover;
    private readonly DispatcherTimer _memoSave;
    private bool _memoReady;

    private readonly double _flyoutDip;
    private IntPtr _hwnd;
    private bool _expanded;
    private bool _pinned;
    private int _outsideTicks;
    private int _lastWaiting;
    private DateTime _peekUntilUtc = DateTime.MinValue;

    internal DockController? Dock { get; set; }

    public BoardWindow(ThemeService theme, double railDip, double flyoutDip)
    {
        _theme = theme;
        _flyoutDip = flyoutDip;
        InitializeComponent();
        DataContext = _vm;

        RailCol.Width = new GridLength(railDip);
        FlyoutCol.Width = new GridLength(flyoutDip);
        Flyout.Width = flyoutDip;
        FlyoutSlide.X = flyoutDip;   // start collapsed (tucked behind the rail)
        Width = railDip + flyoutDip;

        _watcher = new SpoolWatcher(SpoolDir);
        _watcher.Changed += OnSpoolChanged;

        _usage = new UsageWatcher(UsageDir);
        _usage.Changed += OnUsageChanged;

        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => _vm.TickElapsed();

        _sweep = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _sweep.Tick += (_, _) => SweepLiveness();

        _transcript = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _transcript.Tick += (_, _) => RefreshTranscripts();

        _hover = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        _hover.Tick += (_, _) => HoverPoll();

        _memoSave = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _memoSave.Tick += (_, _) => { _memoSave.Stop(); _memo.Save(MemoBox.Text); };

        _vm.PropertyChanged += OnViewModelChanged;

        Loaded += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            _watcher.Start();
            _usage.Start();
            _tick.Start();
            _sweep.Start();
            _transcript.Start();

            MemoBox.Text = _memo.Load();
            MemoWatermark.Visibility = MemoBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _memoReady = true;   // start honoring edits only after the initial load
        };
        Closed += (_, _) =>
        {
            _tick.Stop();
            _sweep.Stop();
            _transcript.Stop();
            _hover.Stop();
            _memoSave.Stop();
            if (_memoReady) _memo.Save(MemoBox.Text);   // flush any pending edit
            _watcher.Dispose();
            _usage.Dispose();
        };
    }

    // ---- expand / collapse ----
    // The flyout opens only on an explicit toggle click (pinned open) or a brief auto-peek. Hover
    // no longer expands. A pinned flyout ignores the cursor-out auto-collapse; a peek does not.

    private void ToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_expanded) { Collapse(); }
        else { _pinned = true; Expand(); }
    }

    private void Expand()
    {
        if (!_expanded)
        {
            _expanded = true;
            AnimateSlide(0);
            UpdateToggleGlyph();
        }
        _outsideTicks = 0;
        if (!_pinned && !_hover.IsEnabled) _hover.Start();   // only peeks need the collapse poll
    }

    private void Collapse()
    {
        if (!_expanded) return;
        _expanded = false;
        _pinned = false;
        _hover.Stop();
        AnimateSlide(_flyoutDip);
        UpdateToggleGlyph();
    }

    /// <summary>Rail toggle shows ‹ when collapsed (opens leftward) and › when expanded (closes).</summary>
    private void UpdateToggleGlyph() =>
        ToggleBtn.Content = _expanded ? "›" : "‹";

    private void AnimateSlide(double toX)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            FlyoutSlide.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null);
            FlyoutSlide.X = toX;
            return;
        }
        var anim = new DoubleAnimation(toX, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        FlyoutSlide.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, anim);
    }

    /// <summary>Collapse once the cursor has left the panel, unless an auto-peek is still holding it open.</summary>
    private void HoverPoll()
    {
        if (!_expanded || _pinned) { _hover.Stop(); return; }

        bool inside = Native.GetCursorPos(out var p)
                      && Native.GetWindowRect(_hwnd, out var r)
                      && r.Contains(p.X, p.Y);
        bool peeking = DateTime.UtcNow < _peekUntilUtc;

        if (inside || peeking) { _outsideTicks = 0; return; }
        if (++_outsideTicks * 90 >= 260) Collapse();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BoardViewModel.WaitingCount)) return;
        int w = _vm.WaitingCount;
        if (w > _lastWaiting) Peek();   // a new session started needing me
        _lastWaiting = w;
    }

    /// <summary>Briefly reveal the flyout when attention is newly needed.</summary>
    private void Peek()
    {
        _peekUntilUtc = DateTime.UtcNow + TimeSpan.FromSeconds(4);
        Expand();
    }

    // ---- data ----

    private void OnSpoolChanged()
    {
        var snapshot = _watcher.Snapshot();
        Dispatcher.BeginInvoke(() => _vm.Reconcile(snapshot));
    }

    private void OnUsageChanged()
    {
        var snapshot = _usage.Snapshot();
        Dispatcher.BeginInvoke(() => _vm.ReconcileUsage(snapshot));
    }

    private void SweepLiveness()
    {
        var now = DateTimeOffset.UtcNow;
        bool changed = false;
        var reap = new List<string>();

        foreach (var sModel in _vm.Sessions)
        {
            if (sModel.ClaudePid is not int pid) continue;
            if (Liveness.IsOwnerAlive(pid, sModel.ClaudeStartedAt)) continue;

            if (sModel.Status != SessionStatus.Dead)
            {
                sModel.MarkDead();
                changed = true;
            }
            else if (now - sModel.StatusSince > DeadGrace)
            {
                reap.Add(sModel.SessionId);
            }
        }

        foreach (var id in reap)
        {
            try { File.Delete(Path.Combine(SpoolDir, id + ".json")); } catch { /* best effort */ }
            changed = true;
        }

        if (changed) _vm.Reconcile(_watcher.Snapshot());
    }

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

    // ---- controls ----

    private void MemoBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        MemoWatermark.Visibility = MemoBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!_memoReady) return;                 // ignore the initial load assignment
        _memoSave.Stop();
        _memoSave.Start();                       // debounce: save 1s after the last keystroke
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void GearBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Dock is null) return;

        var menu = new ContextMenu
        {
            PlacementTarget = GearBtn,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
        };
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
