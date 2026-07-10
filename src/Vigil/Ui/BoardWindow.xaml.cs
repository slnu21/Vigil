using System.Windows;
using System.Windows.Media;
using Vigil.Theme;

namespace Vigil.Ui;

/// <summary>
/// The docked dashboard panel. Phase 1: an empty, theme-aware Mica-style surface that the
/// AppBarHost pins to the screen edge. Session cards populate <c>Body</c> in Phase 3.
/// </summary>
public partial class BoardWindow : Window
{
    private readonly ThemeService _theme;

    public BoardWindow(ThemeService theme)
    {
        _theme = theme;
        InitializeComponent();

        ApplyTheme();
        _theme.Changed += (_, _) => Dispatcher.Invoke(ApplyTheme);
    }

    private void ApplyTheme()
    {
        if (_theme.IsLight)
        {
            Root.Background = Brush(0xF3, 0xF3, 0xF6);
            Brand.Foreground = Brush(0x1A, 0x1A, 0x22);
            EmptyTitle.Foreground = Brush(0x3A, 0x3F, 0x52);
            EmptySub.Foreground = Brush(0x7B, 0x81, 0x9A);
            CloseBtn.Foreground = Brush(0x60, 0x66, 0x7C);
        }
        else
        {
            Root.Background = Brush(0x1E, 0x1E, 0x28);
            Brand.Foreground = Brush(0xE6, 0xE6, 0xEE);
            EmptyTitle.Foreground = Brush(0xC7, 0xCB, 0xDA);
            EmptySub.Foreground = Brush(0x7B, 0x81, 0x9A);
            CloseBtn.Foreground = Brush(0x9A, 0xA0, 0xB4);
        }
    }

    private static SolidColorBrush Brush(byte r, byte g, byte b) =>
        new(Color.FromRgb(r, g, b));

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
}
