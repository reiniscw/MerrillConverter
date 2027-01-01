using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MerrillConverter.App;

/// <summary>Shows a part of the window only when its number is not 0, for example the count of a result that no file has.</summary>
public sealed class NotZeroToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int and not 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
