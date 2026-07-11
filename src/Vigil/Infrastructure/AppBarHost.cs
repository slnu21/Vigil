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
    private readonly double _widthDip;
    private readonly double _minWidthDip;
    private readonly double _maxWidthDip;

    private IntPtr _hwnd;
    private bool _registered;
    private bool _docking;
    private bool _disposed;

    public event Action<string>? Log;

    /// <param name="targetProvider">
    /// Resolves the monitor to dock to, evaluated on every redock so a monitor change takes
    /// effect immediately.
    /// </param>
    public AppBarHost(Window window, Func<MonitorInfo> targetProvider,
        double widthDip = 360, double minWidthDip = 300, double maxWidthDip = 460)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _targetProvider = targetProvider ?? throw new ArgumentNullException(nameof(targetProvider));
        _widthDip = widthDip;
        _minWidthDip = minWidthDip;
        _maxWidthDip = maxWidthDip;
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
            int widthPx = ClampWidth(mon.Dpi);

            var abd = NewAbd();
            abd.uEdge = Native.ABE_RIGHT;
            abd.rc = new Native.RECT
            {
                Left = mon.Bounds.Right - widthPx,
                Top = mon.Bounds.Top,
                Right = mon.Bounds.Right,
                Bottom = mon.Bounds.Bottom,
            };

            Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref abd);
            abd.rc.Left = abd.rc.Right - widthPx;   // re-impose thickness
            Native.SHAppBarMessage(Native.ABM_SETPOS, ref abd);

            if (!force && Native.GetWindowRect(_hwnd, out var cur) && RectEq(cur, abd.rc))
                return;   // no change: swallow the self-induced WM_SETTINGCHANGE

            Native.SetWindowPos(_hwnd, IntPtr.Zero,
                abd.rc.Left, abd.rc.Top, abd.rc.Width, abd.rc.Height,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);

            Log?.Invoke($"Redock dpi={mon.Dpi} widthPx={widthPx} rc={abd.rc}");
        }
        finally { _docking = false; }
    }

    private int ClampWidth(uint dpi)
    {
        // Clamp in DIPs so the panel keeps a consistent visual size, THEN scale to physical px
        // for the target monitor's DPI. (Clamping physical px would shrink it on high-DPI.)
        double dip = Math.Clamp(_widthDip, _minWidthDip, _maxWidthDip);
        return (int)Math.Round(dip * dpi / 96.0);
    }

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
                        // Non-topmost appbar: reserved space is irrelevant to a fullscreen app. No-op.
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
