using System.Collections.Generic;
using System.Linq;
using Vigil.Models;

namespace Vigil.Infrastructure;

/// <summary>
/// Bridges the monitor picker UI to the AppBar: resolves the current docking target from
/// settings, lists the available monitors as labelled choices, and re-docks when the user
/// picks one (persisting the choice).
/// </summary>
internal sealed class DockController
{
    private readonly SettingsStore _settings;
    private readonly AppBarHost _appBar;

    public DockController(SettingsStore settings, AppBarHost appBar)
    {
        _settings = settings;
        _appBar = appBar;
    }

    /// <summary>The monitor to dock to for the saved setting (defaults to primary).</summary>
    public MonitorInfo ResolveTarget() => MonitorLayout.Resolve(_settings.Current.TargetMonitorDevice);

    /// <summary>Monitors as picker entries, ordered left-to-right, primary labelled first.</summary>
    public IReadOnlyList<MonitorChoice> Choices()
    {
        var monitors = MonitorLayout.All().OrderBy(m => m.Bounds.Left).ToList();
        var current = ResolveTarget().DeviceName;

        int secondary = 0;
        int secondaryCount = monitors.Count(m => !m.IsPrimary);
        var choices = new List<MonitorChoice>(monitors.Count);
        foreach (var m in monitors)
        {
            string label;
            if (m.IsPrimary)
            {
                label = "주 모니터";
            }
            else
            {
                secondary++;
                label = secondaryCount > 1 ? $"보조 모니터 {secondary}" : "보조 모니터";
            }
            choices.Add(new MonitorChoice(m.DeviceName, label, m.DeviceName == current));
        }
        return choices;
    }

    /// <summary>Dock to the chosen monitor and persist the choice.</summary>
    public void Select(string deviceName)
    {
        _settings.Current.TargetMonitorDevice = deviceName;
        _settings.Save();
        _appBar.Redock(force: true);
    }
}
