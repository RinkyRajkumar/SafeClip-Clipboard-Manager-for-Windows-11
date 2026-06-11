using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using SafeClip.Models;

namespace SafeClip.Converters;

public sealed class InverseBooleanToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Visibility visibility && visibility != Visibility.Visible;
}

public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class RiskBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value switch
        {
            RiskLevel.Low => new SolidColorBrush(Color.FromRgb(77, 154, 255)),
            RiskLevel.Medium => new SolidColorBrush(Color.FromRgb(245, 181, 66)),
            RiskLevel.High => new SolidColorBrush(Color.FromRgb(255, 119, 72)),
            RiskLevel.Critical => new SolidColorBrush(Color.FromRgb(255, 76, 102)),
            _ => new SolidColorBrush(Color.FromRgb(72, 194, 143))
        };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
