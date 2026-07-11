using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Vigil.Infrastructure;

/// <summary>
/// A single physical monitor: its handle, device name, bounds/work-area (physical px,
/// virtual-screen coordinates) and effective DPI.
/// </summary>
internal readonly record struct MonitorInfo(
    IntPtr Handle, string DeviceName, Native.RECT Bounds, Native.RECT Work, uint Dpi, bool IsPrimary);

/// <summary>Enumerates monitors and resolves a docking target. All coordinates are physical px.</summary>
internal static class MonitorLayout
{
    public static IReadOnlyList<MonitorInfo> All()
    {
        var list = new List<MonitorInfo>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr _, ref Native.RECT _, IntPtr _) =>
        {
            var mi = new Native.MONITORINFOEX { cbSize = Marshal.SizeOf<Native.MONITORINFOEX>() };
            if (Native.GetMonitorInfoEx(h, ref mi))
            {
                uint dpi = 96;
                try { Native.GetDpiForMonitor(h, Native.MDT_EFFECTIVE_DPI, out dpi, out _); }
                catch { /* pre-1607 fallback: assume 96 */ }
                bool primary = (mi.dwFlags & 1) == 1;
                list.Add(new MonitorInfo(h, mi.szDevice, mi.rcMonitor, mi.rcWork, dpi == 0 ? 96 : dpi, primary));
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static MonitorInfo Primary()
    {
        var all = All();
        if (all.Count == 0) throw new InvalidOperationException("No monitors enumerated.");
        foreach (var m in all)
            if (m.IsPrimary) return m;
        return all[0];
    }

    /// <summary>
    /// The docking target for the given saved device name. If null or no longer present, falls
    /// back to the primary monitor (the default).
    /// </summary>
    public static MonitorInfo Resolve(string? deviceName)
    {
        if (!string.IsNullOrEmpty(deviceName))
        {
            foreach (var m in All())
                if (string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
                    return m;
        }
        return Primary();
    }
}
