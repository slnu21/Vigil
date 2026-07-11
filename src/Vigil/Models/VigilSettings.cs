namespace Vigil.Models;

/// <summary>User-adjustable settings, persisted as JSON under %APPDATA%\Vigil\.</summary>
public sealed class VigilSettings
{
    /// <summary>Always-reserved rail thickness in DIPs (the slim, collapsed view).</summary>
    public double RailWidthDip { get; set; } = 56;

    /// <summary>Flyout panel width in DIPs; overlays to the left of the rail on hover (not reserved).</summary>
    public double FlyoutWidthDip { get; set; } = 320;

    /// <summary>
    /// Device name of the monitor to dock to (e.g. "\\.\DISPLAY1"). Null = auto:
    /// the monitor whose right edge is the virtual-screen maximum.
    /// </summary>
    public string? TargetMonitorDevice { get; set; }
}
