using System;
using System.Globalization;
using System.Windows.Data;

namespace GitCodeSearch.Converters;

/// <summary>
/// True when a number is less than <see cref="Limit"/>, e.g. a size too small for what it should show.
/// </summary>
public class LessThanConverter : IValueConverter
{
    public double Limit { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is IConvertible number && number.ToDouble(culture) < Limit;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
