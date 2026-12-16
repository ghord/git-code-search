using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;

namespace GitCodeSearch.Converters;

internal class FileNameConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is string path ? Path.GetFileName(path) : value;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
