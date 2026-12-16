namespace GitCodeSearch.Utilities;

internal static class TextFormat
{
    /// <summary>
    /// "1 file", "2 files"; <paramref name="plural"/> for a word which does not just add an "s", e.g. "repositories".
    /// </summary>
    public static string Plural(int count, string singular, string? plural = null) =>
        $"{count} {(count == 1 ? singular : plural ?? singular + "s")}";
}
