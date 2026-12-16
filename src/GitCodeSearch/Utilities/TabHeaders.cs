using System.Windows;
using System.Windows.Controls;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Whether a <see cref="TabControl"/> with the ModernTabControl style shows its row of headers, separator included.
/// For tabs which can be turned off, e.g. the searches when the setting to keep each search in a tab is off.
/// </summary>
internal static class TabHeaders
{
    public static readonly DependencyProperty IsVisibleProperty = DependencyProperty.RegisterAttached(
        "IsVisible", typeof(bool), typeof(TabHeaders), new PropertyMetadata(true));

    public static bool GetIsVisible(DependencyObject element) => (bool)element.GetValue(IsVisibleProperty);

    public static void SetIsVisible(DependencyObject element, bool value) => element.SetValue(IsVisibleProperty, value);
}
