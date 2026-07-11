using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Vigil.Ui;

/// <summary>true → Collapsed, false → Visible. For "show when the flag is off" cases.</summary>
public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        (value is bool b && b) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
