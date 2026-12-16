using System;
using System.Windows.Data;

namespace GitCodeSearch.Converters;

internal class EnumConverter : IValueConverter
{
    public Type? EnumType { get; set; }

    public object Convert(object value, Type targetType, object? parameter,
                          System.Globalization.CultureInfo culture)
    {
        if (value is Enum e)
        {
            return System.Convert.ToInt32(e, System.Globalization.CultureInfo.InvariantCulture);
        }

        return 0;
    }

    public object ConvertBack(object value, Type targetType, object? parameter,
                              System.Globalization.CultureInfo culture)
    {
        if(EnumType is not null && value is int e)
        {
            return Enum.ToObject(EnumType, e);
        }

        throw new NotSupportedException();
    }
}
