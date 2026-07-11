using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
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

    public BoardWindow(ThemeService theme)
    {
        _theme = theme;
        InitializeComponent();
        DataContext = _vm;

        _watcher = new SpoolWatcher(SpoolDir);
        _watcher.Changed += OnSpoolChanged;

        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => _vm.TickElapsed();

        Loaded += (_, _) =>
        {
            _watcher.Start();
            _tick.Start();
        };
        Closed += (_, _) =>
        {
            _tick.Stop();
            _watcher.Dispose();
        };
    }

    private void OnSpoolChanged()
    {
        // FileSystemWatcher/rescan fire off the UI thread; marshal the reconcile.
        var snapshot = _watcher.Snapshot();
        Dispatcher.BeginInvoke(() => _vm.Reconcile(snapshot));
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
}
