using System;
using System.Globalization;
using System.Windows.Data;

namespace GitCodeSearch.Converters;

/// <summary>
/// Converts a boolean value to a specified value.
/// </summary>
internal class BoolToValueConverter : IValueConverter
{
    /// <summary>
    /// The value to return if the boolean value is true.
    /// </summary>
    public object? TrueValue { get; set; }

    /// <summary>
    /// The value to return if the boolean value is false.
    /// </summary>
    public object? FalseValue { get; set; }

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is true ? TrueValue : FalseValue;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
