using System.Collections.Generic;

namespace GitCodeSearch.Model;

/// <summary>
/// Color of the file names with the given extensions in the search results.
/// </summary>
/// <param name="Extensions">Extensions separated by ';', ',' or spaces, with or without the leading "*." or ".".</param>
/// <param name="Color">Color as "#RRGGBB" or "#AARRGGBB".</param>
internal record FileColor(string Extensions, string Color)
{
    public const string DefaultOtherFilesColor = "#808080";

    /// <summary>
    /// The colors the application used before they could be configured.
    /// </summary>
    public static List<FileColor> Defaults() =>
    [
        new(".cs", "#1E90FF"),
        new(".csproj", "#008000"),
        new(".xml; .props", "#F08080"),
        new(".json", "#CD853F"),
        new(".yaml; .yml", "#BA55D3"),
        new(".js", "#DC143C"),
        new(".ts", "#87CEFA"),
        new(".css", "#FFD700"),
        new(".htm; .html", "#008080"),
        new(".sql", "#9ACD32"),
    ];
}
