using GitCodeSearch.Model;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Brushes for the file names in the search results, from the file colors of the settings.
/// </summary>
public static class FileColors
{
    private static Dictionary<string, Brush>? brushes_;
    private static Brush otherFiles_ = Brushes.Gray;

    /// <summary>
    /// The brush for the extension of the path; the first rule naming an extension wins.
    /// </summary>
    public static Brush GetBrush(string? path)
    {
        if (brushes_ == null)
            Update(Settings.Current.FileColors, Settings.Current.OtherFilesColor);

        string extension = Path.GetExtension(path ?? string.Empty);
        return brushes_!.TryGetValue(extension, out var brush) ? brush : otherFiles_;
    }

    public static void Update(IEnumerable<FileColor> colors, string otherFilesColor)
    {
        var brushes = new Dictionary<string, Brush>(StringComparer.OrdinalIgnoreCase);

        foreach (var fileColor in colors)
        {
            if (!TryParseColor(fileColor.Color, out var color))
                continue;

            var brush = CreateBrush(color);
            foreach (var extension in ParseExtensions(fileColor.Extensions))
                brushes.TryAdd(extension, brush);
        }

        otherFiles_ = TryParseColor(otherFilesColor, out var other) ? CreateBrush(other) : Brushes.Gray;
        brushes_ = brushes;
    }

    /// <summary>
    /// "cs; *.csproj, .xml" gives ".cs", ".csproj" and ".xml".
    /// </summary>
    public static IEnumerable<string> ParseExtensions(string? extensions) =>
        (extensions ?? string.Empty)
            .Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.TrimStart('*').TrimStart('.'))
            .Where(e => e.Length > 0)
            .Select(e => "." + e.ToLowerInvariant())
            .Distinct();

    /// <summary>
    /// Accepts "#RRGGBB" and "#AARRGGBB", the "#" may be left out.
    /// </summary>
    public static bool TryParseColor(string? text, out Color color)
    {
        color = default;
        string hex = (text ?? string.Empty).Trim().TrimStart('#');

        if ((hex.Length != 6 && hex.Length != 8) || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
            return false;

        byte a = hex.Length == 8 ? (byte)(value >> 24) : (byte)255;
        color = Color.FromArgb(a, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    private static Brush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
