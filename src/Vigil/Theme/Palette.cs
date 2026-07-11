using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Vigil.Theme;

/// <summary>
/// Injects the Vigil colour palette into application resources as shared, mutable
/// <see cref="SolidColorBrush"/> instances keyed <c>Vigil.*</c>. On theme change the same
/// brush instances are re-coloured in place, so every element bound via DynamicResource or the
/// status-brush converter updates without rebinding. Values mirror <c>docs/mockup/board.html</c>.
/// </summary>
public static class Palette
{
    // key -> (dark hex, light hex)
    private static readonly (string Key, uint Dark, uint Light)[] Colors =
    {
        ("Vigil.Surface",      0x1D1D26, 0xFFFFFF),
        ("Vigil.Surface2",     0x262631, 0xF5F5F8),
        ("Vigil.Border",       0x2E2E3A, 0xE4E4EC),
        ("Vigil.Text",         0xE7E8F0, 0x1B1B24),
        ("Vigil.TextMuted",    0x9095AB, 0x5C6178),
        ("Vigil.Faint",        0x676C81, 0x8A8FA3),
        ("Vigil.Accent",       0x7C8AF0, 0x4A57D6),
        ("Vigil.St.Permission",0xF0A94B, 0x9A6410),
        ("Vigil.St.Input",     0x7C8AF0, 0x4A57D6),
        ("Vigil.St.Working",   0x47D08D, 0x12854D),
        ("Vigil.St.Idle",      0x6B7180, 0x757A8C),
        ("Vigil.St.Dead",      0xB06A6A, 0xA04E4E),
    };

    private static readonly Dictionary<string, SolidColorBrush> Brushes = new();

    /// <summary>Create the brushes (once) and set them for the given theme. Idempotent.</summary>
    public static void Apply(bool isLight)
    {
        var res = Application.Current.Resources;
        foreach (var (key, dark, light) in Colors)
        {
            Color c = FromRgb(isLight ? light : dark);
            if (Brushes.TryGetValue(key, out var brush))
            {
                brush.Color = c;   // mutate in place → live update
            }
            else
            {
                brush = new SolidColorBrush(c);
                Brushes[key] = brush;
                res[key] = brush;
            }
        }
    }

    private static Color FromRgb(uint rgb) =>
        Color.FromRgb((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));
}
