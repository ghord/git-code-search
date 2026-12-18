using System.Windows;
using System.Windows.Media.Animation;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Shows an element by fading it in, and hides it by fading it out before it is collapsed, in place of a binding of
/// <see cref="UIElement.Visibility"/> which changes at once. The element starts collapsed, so set its Visibility to
/// Collapsed in XAML, as IsShown is false until its binding says otherwise. E.g. the work in progress in the status bar.
/// </summary>
internal static class FadeVisibility
{
    public static readonly DependencyProperty IsShownProperty = DependencyProperty.RegisterAttached(
        "IsShown", typeof(bool), typeof(FadeVisibility), new PropertyMetadata(false, OnIsShownChanged));

    public static bool GetIsShown(DependencyObject element) => (bool)element.GetValue(IsShownProperty);

    public static void SetIsShown(DependencyObject element, bool value) => element.SetValue(IsShownProperty, value);

    private static void OnIsShownChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
            return;

        if ((bool)e.NewValue)
        {
            // a fade out under way turns back from where it is; a collapsed element starts from clear
            var fadeIn = new DoubleAnimation(1, Motion.Fast);
            if (element.Visibility != Visibility.Visible)
                fadeIn.From = 0;

            element.Visibility = Visibility.Visible;
            element.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        }
        else
        {
            var fadeOut = new DoubleAnimation(0, Motion.Normal);
            fadeOut.Completed += (_, _) =>
            {
                // shown again before the end of the fade
                if (!GetIsShown(element))
                    element.Visibility = Visibility.Collapsed;
            };
            element.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }
    }
}
