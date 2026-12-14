using GitCodeSearch.Model;
using GitCodeSearch.Search.Result;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace GitCodeSearch.Search.Provider;

/// <summary>
/// Finds commits which added or removed the searched text (git log -S / -G) and reports every matching file.
/// </summary>
public class CodeHistorySearchProvider(CodeHistorySearchQuery Query) : AbstractSearchProvider(Query)
{
    private const char CommitSeparator = '\x1e';

    private record CommitHeader(string Hash, string LongHash, string ParentHash, string Author, DateTime DateTime, string Message);

    private CommitHeader? currentCommit_;

    public override Repository Repository => Query.Repository;

    public override IEnumerable<string> GetArguments() =>
        GetArguments(["--pretty=format:%x1e%h%x09%H%x09%P%x09%an%x09%ad%x09%s", "--date=iso", "--name-status"]);

    /// <summary>
    /// A result is a file changed in a commit, so the commits are counted by their file lines.
    /// </summary>
    public override IEnumerable<string> GetCountArguments() => GetArguments(["--pretty=format:", "--name-only"]);

    public override bool TryParseCount(string text, out int count)
    {
        count = string.IsNullOrEmpty(text) ? 0 : 1;
        return count > 0;
    }

    private IEnumerable<string> GetArguments(string[] outputOptions)
    {
        yield return "log";
        yield return (Query.IsRegex ? "-G" : "-S") + Query.Expression;

        if (!Query.IsCaseSensitive)
        {
            yield return "--regexp-ignore-case";
        }

        if (!string.IsNullOrEmpty(Query.Author))
        {
            yield return "--author=" + Query.Author;
        }

        foreach (var option in outputOptions)
        {
            yield return option;
        }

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

    public override bool TryParseSearchResult(string text, [NotNullWhen(true)] out ISearchResult? searchResult)
    {
        searchResult = null;

        if (text.StartsWith(CommitSeparator))
        {
            currentCommit_ = ParseCommitHeader(text[1..]);
            return false;
        }

        if (currentCommit_ == null || string.IsNullOrEmpty(text))
            return false;

        var parts = text.Split('\t');

        if (parts.Length < 2)
            return false;

        var commit = currentCommit_;
        searchResult = new CodeHistorySearchResult(commit.Message, commit.Hash, commit.LongHash, commit.ParentHash, commit.Author, commit.DateTime,
            GetChangeType(parts[0]), parts[^1], parts[1], Query);

        return true;
    }

    public override bool TryParseErrorResult(string error, [NotNullWhen(true)] out ISearchResult? errorResult)
    {
        if (error.StartsWith(CommitSeparator))
        {
            errorResult = null;
            return false;
        }

        return base.TryParseErrorResult(error, out errorResult);
    }

    private static CommitHeader? ParseCommitHeader(string text)
    {
        var parts = text.Split('\t', 6);

        if (parts.Length < 6)
            return null;

        if (!DateTime.TryParse(parts[4], null, DateTimeStyles.RoundtripKind, out var date))
            return null;

        string firstParent = parts[2].Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var parent, ..] ? parent : string.Empty;

        return new CommitHeader(parts[0], parts[1], firstParent, parts[3], date, parts[5]);
    }

    private static FileChangeType GetChangeType(string status) => status.Length == 0 ? FileChangeType.Other : status[0] switch
    {
        'A' => FileChangeType.Added,
        'M' => FileChangeType.Modified,
        'D' => FileChangeType.Deleted,
        'R' => FileChangeType.Renamed,
        _ => FileChangeType.Other
    };
}
