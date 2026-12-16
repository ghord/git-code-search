using GitCodeSearch.Utilities;
using System;
using System.Globalization;
using System.Windows.Data;

namespace GitCodeSearch.Converters;

/// <summary>
/// Brush of a file name in the search results, by the extension of the bound path.
/// </summary>
internal class FileTypeToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        FileColors.GetBrush(value as string);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
