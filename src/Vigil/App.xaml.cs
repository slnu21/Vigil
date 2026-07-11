using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Vigil.Infrastructure;
using Vigil.Theme;
using Vigil.Ui;

namespace Vigil;

public partial class App : Application
{
    private SingleInstance? _single;
    private readonly SettingsStore _settings = new();
    private ThemeService? _theme;
    private AppBarHost? _appBar;
    private BoardWindow? _board;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _single = new SingleInstance("Vigil");
        if (!_single.IsFirstInstance)
        {
            Shutdown();
            return;
        }

        // Layered defense so a crash never leaves the work area reserved.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _appBar?.Dispose();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { LogError(e.ExceptionObject as Exception); _appBar?.Dispose(); };
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _settings.Load();
        _theme = new ThemeService();
        Palette.Apply(_theme.IsLight);
        _theme.Changed += (_, _) => Dispatcher.Invoke(() => Palette.Apply(_theme!.IsLight));

        // Load the pixel-pet sprites (deployed by tools/prep-sprites.ps1).
        var spritesDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil", "sprites");
        Sprites.AnimalRegistry.Current = new Sprites.AnimalRegistry(spritesDir);

        var s = _settings.Current;
        _board = new BoardWindow(_theme, s.RailWidthDip, s.FlyoutWidthDip);
        _appBar = new AppBarHost(_board,
            () => MonitorLayout.Resolve(_settings.Current.TargetMonitorDevice),
            s.RailWidthDip, s.RailWidthDip + s.FlyoutWidthDip);
        _board.Dock = new DockController(_settings, _appBar);
        _board.SourceInitialized += (_, _) => _appBar!.Attach();
        _board.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError(e.Exception);
        _appBar?.Dispose();
        // Keep running: a rendering glitch should never take the dashboard down mid-session.
        e.Handled = true;
    }

    private static void LogError(Exception? ex)
    {
        if (ex is null) return;
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vigil");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "error.log"),
                $"{DateTime.Now:o}  {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { /* logging must not throw */ }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _appBar?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }
}
