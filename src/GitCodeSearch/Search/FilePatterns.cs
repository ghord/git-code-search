using System;
using System.Collections.Generic;

namespace GitCodeSearch.Search;

internal static class FilePatterns
{
    /// <summary>
    /// Splits the file filter, e.g. "*.cs; *.xaml", into git pathspecs.
    /// The spaces around a pattern are left out (git would look for a file name starting with a space),
    /// and so are the empty ones (git rejects an empty pathspec); no pattern means all files.
    /// </summary>
    public static IEnumerable<string> Split(string? pattern) =>
        (pattern ?? string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
