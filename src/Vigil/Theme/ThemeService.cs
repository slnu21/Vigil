using System;
using System.Windows.Media;
using Microsoft.Win32;

namespace Vigil.Theme;

/// <summary>
/// Detects light/dark mode and the system accent colour from the registry, and re-reads them
/// when Windows raises a preference change. (Ported from OrbitDock/Pulsar.)
/// </summary>
public sealed class ThemeService
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string DwmKey = @"Software\Microsoft\Windows\DWM";

    private static readonly Color DefaultAccent = Color.FromRgb(0x6E, 0x79, 0xF0);

    public bool IsLight { get; private set; }
    public Color Accent { get; private set; } = DefaultAccent;

    public event EventHandler? Changed;

    public ThemeService()
    {
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        Refresh();
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
            Refresh();
    }

    public void Refresh()
    {
        IsLight = ReadIsLight();
        Accent = ReadAccent();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static bool ReadIsLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            if (key?.GetValue("AppsUseLightTheme") is int i) return i != 0;
        }
        catch { /* default below */ }
        return true;
    }

    private Color ReadAccent()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(DwmKey);
            if (key?.GetValue("ColorizationColor") is int argb)
            {
                byte r = (byte)((argb >> 16) & 0xFF);
                byte g = (byte)((argb >> 8) & 0xFF);
                byte b = (byte)(argb & 0xFF);
                return Color.FromRgb(r, g, b);
            }
        }
        catch { /* keep current */ }
        return Accent;
    }
}
