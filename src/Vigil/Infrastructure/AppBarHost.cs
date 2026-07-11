using System;
using System.Windows;
using System.Windows.Interop;

namespace Vigil.Infrastructure;

/// <summary>
/// Docks a WPF window to a screen edge as a true Windows AppBar, reserving work area so
/// maximized windows never cover it (the mechanism the taskbar itself uses).
///
/// Verified in the Phase 0 spike: reserving 360 DIP on the rightmost monitor shrank its
/// work area by exactly the DPI-scaled pixel width, restored cleanly on <c>ABM_REMOVE</c>,
/// and Windows auto-reclaimed within ~2s even on a hard kill.
///
/// All AppBar geometry is in physical pixels / virtual-screen coordinates — never WPF DIPs,
/// which vary per-monitor under PerMonitorV2. Position the window only via SetWindowPos.
/// </summary>
internal sealed class AppBarHost : IDisposable
{
    private readonly Window _window;
    private readonly Func<MonitorInfo> _targetProvider;

    /// <summary>Reserved work-area thickness (the always-visible rail).</summary>
    private readonly double _reserveWidthDip;

    /// <summary>Actual window width — wider than the reservation so the flyout overlays to the
    /// left without reserving space. Only <see cref="_reserveWidthDip"/> is handed to the shell.</summary>
    private readonly double _windowWidthDip;

    private IntPtr _hwnd;
    private bool _registered;
    private bool _docking;
    private bool _disposed;

    public event Action<string>? Log;

    /// <param name="targetProvider">
    /// Resolves the monitor to dock to, evaluated on every redock so a monitor change takes
    /// effect immediately.
    /// </param>
    /// <param name="reserveWidthDip">Rail thickness reserved from the work area.</param>
    /// <param name="windowWidthDip">Full window width (rail + collapsed flyout region).</param>
    public AppBarHost(Window window, Func<MonitorInfo> targetProvider,
        double reserveWidthDip = 56, double windowWidthDip = 376)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _targetProvider = targetProvider ?? throw new ArgumentNullException(nameof(targetProvider));
        _reserveWidthDip = reserveWidthDip;
        _windowWidthDip = Math.Max(windowWidthDip, reserveWidthDip);
    }

    /// <summary>Call from the window's <see cref="Window.SourceInitialized"/>.</summary>
    public void Attach()
    {
        _hwnd = new WindowInteropHelper(_window).Handle;
        if (_hwnd == IntPtr.Zero)
            throw new InvalidOperationException("AppBarHost.Attach requires a realized HWND (call from SourceInitialized).");

        HwndSource.FromHwnd(_hwnd)!.AddHook(WndProc);

        // Drop out of Alt-Tab.
        long ex = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE).ToInt64();
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, new IntPtr(ex | Native.WS_EX_TOOLWINDOW));

        var abd = NewAbd();
        _registered = Native.SHAppBarMessage(Native.ABM_NEW, ref abd) != IntPtr.Zero;
        Log?.Invoke($"ABM_NEW registered={_registered}");

        Redock(force: true);
    }

    /// <summary>
    /// ABM_QUERYPOS slides the rect to avoid other appbars but does NOT preserve the requested
    /// thickness, so we re-impose it before ABM_SETPOS, then move the window to the final rect.
    /// The <paramref name="force"/>=false path guards against the feedback loop where our own
    /// ABM_SETPOS re-raises WM_SETTINGCHANGE.
    /// </summary>
    public void Redock(bool force)
    {
        if (_docking || !_registered) return;
        _docking = true;
        try
        {
            MonitorInfo mon = _targetProvider();
            int railPx = Scale(_reserveWidthDip, mon.Dpi);
            int winPx = Scale(_windowWidthDip, mon.Dpi);

            // Reserve only the rail from the work area.
            var abd = NewAbd();
            abd.uEdge = Native.ABE_RIGHT;
            abd.rc = new Native.RECT
            {
                Left = mon.Bounds.Right - railPx,
                Top = mon.Bounds.Top,
                Right = mon.Bounds.Right,
                Bottom = mon.Bounds.Bottom,
            };

            Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref abd);
            abd.rc.Left = abd.rc.Right - railPx;   // re-impose rail thickness
            Native.SHAppBarMessage(Native.ABM_SETPOS, ref abd);

            // Position the (wider) window: right edge on the reserved rail's right edge, extending
            // left over the work area. The extra width beyond the rail is a transparent overlay
            // region that the flyout animates into — it is NOT reserved.
            int winLeft = abd.rc.Right - winPx;
            int winTop = abd.rc.Top;
            int winHeight = abd.rc.Height;

            if (!force && Native.GetWindowRect(_hwnd, out var cur)
                && cur.Left == winLeft && cur.Top == winTop
                && cur.Width == winPx && cur.Height == winHeight)
                return;   // no change: swallow the self-induced WM_SETTINGCHANGE

            Native.SetWindowPos(_hwnd, IntPtr.Zero,
                winLeft, winTop, winPx, winHeight,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);

            Log?.Invoke($"Redock dpi={mon.Dpi} railPx={railPx} winPx={winPx} rail={abd.rc}");
        }
        finally { _docking = false; }
    }

    /// <summary>DIP → physical px for the target monitor's DPI (consistent visual size across DPIs).</summary>
    private static int Scale(double dip, uint dpi) => Math.Max(1, (int)Math.Round(dip * dpi / 96.0));

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case Native.WM_APPBAR:
                switch (wParam.ToInt32())
                {
                    case Native.ABN_POSCHANGED:
                    case Native.ABN_STATECHANGE:
                        Redock(force: true);
                        handled = true;
                        break;
                    case Native.ABN_FULLSCREENAPP:
                        // The rail is Topmost (so the flyout can overlay); drop it below a
                        // fullscreen app (game/video) and restore when it closes.
                        _window.Topmost = lParam == IntPtr.Zero;
                        handled = true;
                        break;
                }
                break;

            case Native.WM_DISPLAYCHANGE:
                Redock(force: true);
                break;

            case Native.WM_DPICHANGED:
                // Ignore the suggested rect (meant for ordinary windows); recompute at new DPI.
                Redock(force: true);
                handled = true;
                break;

            case Native.WM_SETTINGCHANGE:
                Redock(force: false);
                break;
        }
        return IntPtr.Zero;
    }

    private static bool RectEq(Native.RECT a, Native.RECT b) =>
        a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;

    private Native.APPBARDATA NewAbd() => new()
    {
        cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.APPBARDATA>(),
        hWnd = _hwnd,
        uCallbackMessage = Native.WM_APPBAR,
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (!_registered) return;
        _registered = false;
        var abd = NewAbd();
        Native.SHAppBarMessage(Native.ABM_REMOVE, ref abd);
        Log?.Invoke("ABM_REMOVE");
    }
}
