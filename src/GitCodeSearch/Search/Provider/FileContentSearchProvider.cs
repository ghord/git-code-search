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

internal class FileContentSearchProvider(FileContentSearchQuery Query) : AbstractSearchProvider(Query)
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

        foreach (var argument in BranchArguments)
        {
            yield return argument;
        }

        yield return "--";

        foreach (var pattern in FilePatterns.Split(Query.Pattern))
        {
            yield return pattern;
        }
    }

    /// <summary>
    /// Parses "[branch:]path:line:column:text". The text is in the encoding of the file, which need not be UTF-8
    /// (see <see cref="TextDecoding"/>), and the column git reports counts its bytes: the column is found in the bytes,
    /// before they are decoded. The rest is git's own UTF-8, of which only the path becomes a string.
    /// </summary>
    public override bool TryParseSearchResult(byte[] lineBytes, [NotNullWhen(true)] out ISearchResult? searchResult)
    {
        const int MaxLineLength = 8_000;
        searchResult = null;
        var bytes = lineBytes.AsSpan();

        if (TryParseBinaryFile(bytes, out var binaryFile))
        {
            searchResult = binaryFile;
            return true;
        }

        if (!TrySkipBranch(ref bytes))
            return false;

        // only the line text can contain ':', it is the last part
        int pathEnd = bytes.IndexOf((byte)':');
        if (pathEnd < 0)
            return false;

        var path = bytes[..pathEnd];
        bytes = bytes[(pathEnd + 1)..];

        int lineEnd = bytes.IndexOf((byte)':');
        if (lineEnd < 0 || !int.TryParse(bytes[..lineEnd], out int line))
            return false;

        bytes = bytes[(lineEnd + 1)..];

        int columnEnd = bytes.IndexOf((byte)':');
        if (columnEnd < 0 || !int.TryParse(bytes[..columnEnd], out int byteColumn))
            return false;

        var textBytes = bytes[(columnEnd + 1)..];
        var encoding = TextDecoding.Detect(textBytes);
        string lineText = encoding.GetString(textBytes);
        int column = GetCharColumn(textBytes, byteColumn, encoding);
        int length = GetMatchLength(lineText, column);

        var shortLine = lineText.AsSpan(0, Math.Min(lineText.Length, MaxLineLength));
        var trimmedLine = shortLine.TrimStart();
        searchResult = new FileContentSearchResult(trimmedLine.ToString(), Encoding.UTF8.GetString(path), line, column, length, Query,
            shortLine.Length - trimmedLine.Length);

        return true;
    }

    /// <summary>
    /// "branch:" in front of a line of a search in a branch, as bytes; empty for the working tree.
    /// </summary>
    private readonly byte[] branchPrefix_ = Query.Branch == Branch.Empty ? [] : Encoding.UTF8.GetBytes(Query.Branch + ":");

    /// <summary>
    /// Moves past "branch:" at the start of the line; false for a line of another branch.
    /// </summary>
    private bool TrySkipBranch(ref Span<byte> bytes)
    {
        if (!bytes.StartsWith(branchPrefix_))
            return false;

        bytes = bytes[branchPrefix_.Length..];
        return true;
    }

    /// <summary>
    /// Parses "Binary file [branch:]path matches"; a line of a text file starts with its path instead.
    /// </summary>
    private bool TryParseBinaryFile(Span<byte> bytes, [NotNullWhen(true)] out BinaryFileSearchResult? result)
    {
        var prefix = "Binary file "u8;
        var suffix = " matches"u8;
        result = null;

        if (!bytes.StartsWith(prefix) || !bytes.EndsWith(suffix) || bytes.Length <= prefix.Length + suffix.Length)
            return false;

        var path = bytes[prefix.Length..^suffix.Length];

        if (!TrySkipBranch(ref path))
            return false;

        result = new BinaryFileSearchResult(Encoding.UTF8.GetString(path), Query);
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
