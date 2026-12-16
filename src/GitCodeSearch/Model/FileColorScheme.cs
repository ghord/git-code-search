using System.Collections.Generic;

namespace GitCodeSearch.Model;

/// <summary>
/// A predefined set of file colors; picking it in the settings fills the file color rules, which stay editable.
/// </summary>
internal record FileColorScheme(string Name, string Description, IReadOnlyList<FileColor> Colors, string OtherFilesColor)
{
    public static FileColorScheme Default { get; } = new(
        "Default", "The original colors, one per common file type.",
        FileColor.Defaults(), FileColor.DefaultOtherFilesColor);

    public static IReadOnlyList<FileColorScheme> All { get; } =
    [
        Default,
        new("By category", "One color per kind of file: code, projects, web, data, SQL, scripts and documents.",
        [
            new(".cs; .vb; .fs; .cpp; .c; .h; .hpp; .java; .py; .go; .rs", "#3B82F6"),
            new(".csproj; .vbproj; .fsproj; .vcxproj; .sln; .slnx; .props; .targets", "#16A34A"),
            new(".js; .jsx; .ts; .tsx; .html; .htm; .css; .scss; .less; .vue", "#EA580C"),
            new(".json; .xml; .xaml; .yaml; .yml; .config; .resx; .toml; .ini", "#8B5CF6"),
            new(".sql", "#CA8A04"),
            new(".ps1; .psm1; .sh; .bat; .cmd", "#0D9488"),
            new(".md; .txt; .rst", "#DB2777"),
        ], "#808080"),
        new("Vivid", "Strong, clearly different colors for the common file types.",
        [
            new(".cs", "#2563EB"),
            new(".csproj; .sln; .slnx", "#16A34A"),
            new(".xaml", "#7C3AED"),
            new(".xml; .props; .targets", "#DB2777"),
            new(".json", "#EA580C"),
            new(".yaml; .yml", "#C026D3"),
            new(".js; .jsx", "#DC2626"),
            new(".ts; .tsx", "#0891B2"),
            new(".css; .scss", "#CA8A04"),
            new(".html; .htm", "#0D9488"),
            new(".sql", "#65A30D"),
            new(".md", "#A16207"),
        ], "#6B7280"),
        new("Muted", "Soft colors, calm for long lists of results.",
        [
            new(".cs", "#5B7DB1"),
            new(".csproj", "#5E8C61"),
            new(".xml; .props", "#A0727A"),
            new(".json", "#A07E5B"),
            new(".yaml; .yml", "#8A6FA0"),
            new(".js", "#A86464"),
            new(".ts", "#5E8FA6"),
            new(".css", "#A69458"),
            new(".htm; .html", "#5A8F8A"),
            new(".sql", "#7F9A5A"),
        ], "#8A8A8A"),
        new("Code first", "Source files in the accent blue, projects and configuration in gray.",
        [
            new(".csproj; .vbproj; .vcxproj; .sln; .slnx; .props; .targets; .json; .xml; .yaml; .yml; .config; .resx", "#6B7280"),
        ], "#2563EB"),
    ];
}
