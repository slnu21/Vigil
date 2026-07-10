using System;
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
        AppDomain.CurrentDomain.UnhandledException += (_, _) => _appBar?.Dispose();
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _settings.Load();
        _theme = new ThemeService();

        var s = _settings.Current;
        _board = new BoardWindow(_theme);
        _board.SourceInitialized += (_, _) =>
        {
            _appBar = new AppBarHost(_board, s.WidthDip, s.MinWidthPx, s.MaxWidthPx);
            _appBar.Attach();
        };
        _board.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _appBar?.Dispose();
        // Keep running: a rendering glitch should never take the dashboard down mid-session.
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _appBar?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }
}
