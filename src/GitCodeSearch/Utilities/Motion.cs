using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Durations and easing of the small animations of the interface, such as the hover of a button, used by the styles with x:Static.
/// When the animations of Windows are off (Settings, Accessibility, Visual effects, Animation effects), the durations are zero
/// and the controls change at once, as they did before the animations. The setting is read once, at the start of the application.
/// </summary>
internal static class Motion
{
    /// <summary>Whether the animations of Windows are on, for an animation which has no duration to set to zero, such as one which runs on.</summary>
    public static bool IsEnabled { get; } = SystemParameters.ClientAreaAnimation;

    /// <summary>For a state the mouse enters, such as a hover or a press.</summary>
    public static Duration Fast { get; } = Make(90);

    /// <summary>For a state the mouse leaves, and for a change of selection.</summary>
    public static Duration Normal { get; } = Make(160);

    /// <summary>Starts fast and slows down to the end, the motion of an answer to the user.</summary>
    public static IEasingFunction Ease { get; } = MakeEase();

    private static Duration Make(int milliseconds) =>
        new(IsEnabled ? TimeSpan.FromMilliseconds(milliseconds) : TimeSpan.Zero);

    private static CubicEase MakeEase()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        ease.Freeze();
        return ease;
    }
}
