using System;
using System.Globalization;
using System.Windows.Data;

namespace GitCodeSearch.Converters;

/// <summary>
/// Checks a radio button when the bound enum has the value named by the parameter, and sets that value when it is checked.
/// </summary>
internal class EnumMatchConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Enum e && parameter is string name && string.Equals(e.ToString(), name, StringComparison.Ordinal);

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is string name ? Enum.Parse(targetType, name) : Binding.DoNothing;
}
