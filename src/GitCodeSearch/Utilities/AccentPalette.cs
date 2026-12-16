using System;
using System.Windows.Media;

namespace GitCodeSearch.Utilities;

/// <summary>
/// The shades of an accent color the styles use: buttons, check boxes, switches, the selected tab, focus and selection.
/// </summary>
/// <param name="ItemSelection">The selected item of a list, a little stronger than <paramref name="Selection"/>, so it shows among many rows;
/// the text on it keeps its own colors.</param>
/// <param name="ItemSelectionHover">The selected item of a list under the mouse.</param>
internal record AccentPalette(Color Accent, Color Border, Color Hover, Color Pressed, Color Focus, Color Selection, Color OnAccent,
    Color ItemSelection, Color ItemSelectionHover)
{
    /// <summary>
    /// Text on the accent when white would be hard to read on it, e.g. on yellow; the foreground color of the light theme.
    /// </summary>
    public static readonly Color DarkText = Color.FromRgb(0x1F, 0x29, 0x37);

    /// <summary>
    /// White text needs at least this contrast to the accent, the WCAG minimum for large text and controls.
    /// </summary>
    private const double MinWhiteContrast = 3.0;

    /// <param name="background">Background the selection is shown on, e.g. the card color of the theme.</param>
    public static AccentPalette Create(Color accent, bool dark, Color background)
    {
        accent.A = 255;

        return new AccentPalette(
            Accent: accent,
            Border: Mix(accent, Colors.Black, 0.12),
            Hover: Mix(accent, Colors.White, 0.15),
            Pressed: Mix(accent, Colors.Black, dark ? 0.25 : 0.3),
            // the focus border has to stand out from the accent itself and from the background
            Focus: dark ? Mix(accent, Colors.White, 0.35) : Mix(accent, Colors.Black, 0.25),
            Selection: Mix(background, accent, dark ? 0.3 : 0.12),
            OnAccent: ContrastRatio(Colors.White, accent) >= MinWhiteContrast ? Colors.White : DarkText,
            ItemSelection: Mix(background, accent, dark ? 0.35 : 0.16),
            ItemSelectionHover: Mix(background, accent, dark ? 0.42 : 0.22));
    }

    /// <summary>
    /// <paramref name="from"/> moved by <paramref name="amount"/> (0 to 1) towards <paramref name="to"/>.
    /// </summary>
    public static Color Mix(Color from, Color to, double amount)
    {
        static byte Channel(byte a, byte b, double t) => (byte)Math.Round(a + (b - a) * t);
        return Color.FromRgb(Channel(from.R, to.R, amount), Channel(from.G, to.G, amount), Channel(from.B, to.B, amount));
    }

    /// <summary>
    /// The WCAG contrast ratio, from 1 (same color) to 21 (black on white).
    /// </summary>
    public static double ContrastRatio(Color a, Color b)
    {
        double first = RelativeLuminance(a), second = RelativeLuminance(b);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    private static double RelativeLuminance(Color color)
    {
        static double Linear(byte channel)
        {
            double c = channel / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }
}
