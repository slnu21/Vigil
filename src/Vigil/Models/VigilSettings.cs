namespace Vigil.Models;

/// <summary>User-adjustable settings, persisted as JSON under %APPDATA%\Vigil\.</summary>
public sealed class VigilSettings
{
    /// <summary>Panel thickness in DIPs; physical width derives from the target monitor DPI.</summary>
    public double WidthDip { get; set; } = 360;

    /// <summary>Lower/upper bounds on the width in DIPs (so it stays a consistent visual size
    /// across monitor DPIs), applied before scaling to physical pixels.</summary>
    public double MinWidthDip { get; set; } = 300;
    public double MaxWidthDip { get; set; } = 460;

    /// <summary>
    /// Device name of the monitor to dock to (e.g. "\\.\DISPLAY1"). Null = auto:
    /// the monitor whose right edge is the virtual-screen maximum.
    /// </summary>
    public string? TargetMonitorDevice { get; set; }
}
