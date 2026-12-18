using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace GitCodeSearch.Utilities;

/// <summary>
/// The value of a progress bar, which the bar moves up to smoothly rather than in a jump for each step, such as one
/// repository of many. A lower value, as when the next search starts from zero, is set at once.
/// Bind it in place of <see cref="RangeBase.Value"/>.
/// </summary>
internal static class SmoothProgress
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.RegisterAttached(
        "Value", typeof(double), typeof(SmoothProgress), new PropertyMetadata(0.0, OnValueChanged));

    public static double GetValue(DependencyObject element) => (double)element.GetValue(ValueProperty);

    public static void SetValue(DependencyObject element, double value) => element.SetValue(ValueProperty, value);

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not RangeBase bar)
            return;

        double to = (double)e.NewValue;
        double shown = bar.Value; // with an animation under way, where it is now

        bar.Value = to;
        bar.BeginAnimation(RangeBase.ValueProperty, to > shown
            ? new DoubleAnimation(shown, to, Motion.Normal) { EasingFunction = Motion.Ease }
            : null);
    }
}
