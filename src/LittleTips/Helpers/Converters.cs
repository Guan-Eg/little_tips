using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace LittleTips.Helpers;

/// <summary>true → Visible，false → Collapsed。</summary>
public sealed partial class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        value is Visibility.Visible;
}

/// <summary>true → 参数指定的不透明度（默认 1.0），false → 0。</summary>
public sealed partial class BoolToOpacityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not true) return 0d;

        return parameter is string text &&
               double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var opacity)
            ? opacity
            : 1d;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
