namespace Vigil.Infrastructure;

/// <summary>One entry in the monitor picker: the device name, a friendly label, and whether it is the current target.</summary>
internal readonly record struct MonitorChoice(string DeviceName, string Label, bool IsCurrent);
