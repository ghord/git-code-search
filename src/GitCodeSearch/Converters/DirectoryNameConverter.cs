using System;
using System.Globalization;
using System.Windows.Data;

namespace GitCodeSearch.Converters;

/// <summary>
/// Returns the directory of a git path, kept with '/' separators; a file in the repository root has an empty directory.
/// </summary>
internal class DirectoryNameConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string path)
            return value;

        int separator = path.LastIndexOf('/');
        return separator > 0 ? path[..separator] : string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
