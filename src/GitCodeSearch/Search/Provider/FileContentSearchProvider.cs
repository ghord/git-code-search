using GitCodeSearch.Model;
using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;

namespace GitCodeSearch.Search.Provider;

public class FileContentSearchProvider(FileContentSearchQuery Query) : AbstractSearchProvider(Query)
{
    private readonly Regex? matchRegex_ = CreateMatchRegex(Query);

    public override Repository Repository => Query.Repository;

    public override IEnumerable<string> GetArguments() => GetArguments(["--line-number", "--column"]);

    /// <summary>
    /// Prints "[branch:]path:count" per file, the count being the number of matching lines.
    /// Binary files are skipped, the search reports them only as "Binary file ... matches" (<see cref="BinaryFileSearchResult"/>).
    /// </summary>
    public override IEnumerable<string> GetCountArguments() => GetArguments(["--count", "-I"]);

    public override bool TryParseCount(string text, out int count)
    {
        count = 0;
        int separator = text.LastIndexOf(':');
        return separator >= 0 && int.TryParse(text.AsSpan(separator + 1), out count);
    }

    private IEnumerable<string> GetArguments(string[] outputOptions)
    {
        yield return "grep";
        yield return Query.IsRegex ? "--perl-regexp" : "--fixed-strings";
        yield return "--no-color";

        foreach (var option in outputOptions)
        {
            yield return option;
        }

        if (!Query.IsCaseSensitive)
        {
            yield return "--ignore-case";
        }

        if (Query.IsWholeWord)
        {
            yield return "--word-regexp";
        }

        yield return "-e";
        yield return Query.Expression;

        if (Query.Branch != Branch.Empty)
        {
            // a favourite branch is typed by the user, "--output=..." must not become an option
            yield return "--end-of-options";
            yield return Query.Branch;
        }

        yield return "--";

        foreach (var pattern in FilePatterns.Split(Query.Pattern))
        {
            yield return pattern;
        }
    }

    public override bool TryParseSearchResult(string text, [NotNullWhen(true)] out ISearchResult? searchResult) =>
        TryParseSearchResult(Encoding.UTF8.GetBytes(text), out searchResult);

    /// <summary>
    /// Parses "[branch:]path:line:column:text". The text is in the encoding of the file, which need not be UTF-8
    /// (see <see cref="TextDecoding"/>), and the column git reports counts its bytes: the column is found in the bytes,
    /// before they are decoded. The rest is git's own UTF-8.
    /// </summary>
    public override bool TryParseSearchResult(byte[] lineBytes, [NotNullWhen(true)] out ISearchResult? searchResult)
    {
        const int MaxLineLength = 8_000;
        searchResult = null;

        if (TryParseBinaryFile(Encoding.UTF8.GetString(lineBytes), out var binaryFile))
        {
            searchResult = binaryFile;
            return true;
        }

        // only the line text can contain ':', it is the last part
        int offset = Query.Branch != Branch.Empty ? 1 : 0;
        int textStart = 0;

        for (int i = 0; i < offset + 3; i++)
        {
            int colon = lineBytes.AsSpan(textStart).IndexOf((byte)':');
            if (colon < 0)
                return false;

            textStart += colon + 1;
        }

        var parts = Encoding.UTF8.GetString(lineBytes, 0, textStart - 1).Split(':');

        if (Query.Branch != Branch.Empty && parts[0] != Query.Branch)
            return false;

        var path = parts[offset];

        if (!int.TryParse(parts[offset + 1], out int line))
            return false;

        if (!int.TryParse(parts[offset + 2], out int byteColumn))
            return false;

        var textBytes = lineBytes.AsSpan(textStart);
        var encoding = TextDecoding.Detect(textBytes);
        string lineText = encoding.GetString(textBytes);
        int column = GetCharColumn(textBytes, byteColumn, encoding);
        int length = GetMatchLength(lineText, column);

        string shortLine = lineText.Substring(0, Math.Min(lineText.Length, MaxLineLength));
        string trimmedLine = shortLine.TrimStart();
        searchResult = new FileContentSearchResult(trimmedLine, path, line, column, length, Query, shortLine.Length - trimmedLine.Length);

        return true;
    }

    /// <summary>
    /// Parses "Binary file [branch:]path matches"; a line of a text file starts with its path instead.
    /// </summary>
    private bool TryParseBinaryFile(string text, [NotNullWhen(true)] out BinaryFileSearchResult? result)
    {
        const string Prefix = "Binary file ";
        const string Suffix = " matches";
        result = null;

        if (!text.StartsWith(Prefix, StringComparison.Ordinal) || !text.EndsWith(Suffix, StringComparison.Ordinal)
            || text.Length <= Prefix.Length + Suffix.Length)
            return false;

        string path = text[Prefix.Length..^Suffix.Length];

        if (Query.Branch != Branch.Empty)
        {
            string branchPrefix = Query.Branch + ":";
            if (!path.StartsWith(branchPrefix, StringComparison.Ordinal))
                return false;

            path = path[branchPrefix.Length..];
        }

        result = new BinaryFileSearchResult(path, Query);
        return true;
    }

    /// <summary>
    /// git grep reports a 1-based byte offset, the editor expects a 1-based UTF-16 column.
    /// </summary>
    private static int GetCharColumn(ReadOnlySpan<byte> textBytes, int byteColumn, Encoding encoding)
    {
        int byteCount = Math.Clamp(byteColumn - 1, 0, textBytes.Length);
        return encoding.GetCharCount(textBytes[..byteCount]) + 1;
    }

    private int GetMatchLength(string lineText, int column)
    {
        if (matchRegex_ == null)
            return Query.Expression.Length;

        try
        {
            var match = matchRegex_.Match(lineText, Math.Min(column - 1, lineText.Length));
            return match.Success && match.Index == column - 1 ? match.Length : Query.Expression.Length;
        }
        catch (RegexMatchTimeoutException)
        {
            return Query.Expression.Length;
        }
    }

    private static Regex? CreateMatchRegex(FileContentSearchQuery query)
    {
        if (!query.IsRegex)
            return null;

        try
        {
            var options = query.IsCaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase;
            return new Regex(query.Expression, options, TimeSpan.FromMilliseconds(100));
        }
        catch (ArgumentException ex)
        {
            Debug.WriteLine($"CreateMatchRegex: {ex.Message}");
            return null;
        }
    }
}
