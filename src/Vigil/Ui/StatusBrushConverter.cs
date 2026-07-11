using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Vigil.Ui;

/// <summary>
/// Resolves a status color key ("Permission"/"Input"/…/"None") to the shared, theme-mutable
/// <see cref="SolidColorBrush"/> stored in application resources as <c>Vigil.St.&lt;key&gt;</c>.
/// Because the brush instance is reused and its Color is mutated on theme change, bound
/// elements re-colour without rebinding. "None" (idle stripe) maps to transparent.
/// </summary>
public sealed class StatusBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value as string;
        if (string.IsNullOrEmpty(key) || key == "None")
            return Brushes.Transparent;

        if (Application.Current?.Resources[$"Vigil.St.{key}"] is Brush b)
            return b;

        return Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
