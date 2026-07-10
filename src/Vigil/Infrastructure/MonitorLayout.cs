using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Vigil.Infrastructure;

/// <summary>
/// A single physical monitor: its handle, bounds/work-area (physical px, virtual-screen
/// coordinates) and effective DPI.
/// </summary>
internal readonly record struct MonitorInfo(IntPtr Handle, Native.RECT Bounds, Native.RECT Work, uint Dpi, bool IsPrimary);

/// <summary>Enumerates monitors and picks a docking target. All coordinates are physical px.</summary>
internal static class MonitorLayout
{
    public static IReadOnlyList<MonitorInfo> All()
    {
        var list = new List<MonitorInfo>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr _, ref Native.RECT _, IntPtr _) =>
        {
            var mi = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
            if (Native.GetMonitorInfo(h, ref mi))
            {
                uint dpi = 96;
                try { Native.GetDpiForMonitor(h, Native.MDT_EFFECTIVE_DPI, out dpi, out _); }
                catch { /* pre-1607 fallback: assume 96 */ }
                bool primary = (mi.dwFlags & 1) == 1;
                list.Add(new MonitorInfo(h, mi.rcMonitor, mi.rcWork, dpi == 0 ? 96 : dpi, primary));
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    /// <summary>
    /// Default docking target: the monitor whose right edge is the virtual-screen maximum
    /// (the outer right edge). Falls back to the primary, then to the first monitor.
    /// </summary>
    public static MonitorInfo RightmostOuter()
    {
        var all = All();
        if (all.Count == 0)
            throw new InvalidOperationException("No monitors enumerated.");

        MonitorInfo best = all[0];
        foreach (var m in all)
            if (m.Bounds.Right > best.Bounds.Right) best = m;
        return best;
    }
}
