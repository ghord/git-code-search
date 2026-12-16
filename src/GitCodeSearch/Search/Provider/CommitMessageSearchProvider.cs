using GitCodeSearch.Model;
using GitCodeSearch.Search.Result;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace GitCodeSearch.Search.Provider;

internal class CommitMessageSearchProvider(CommitMessageSearchQuery Query) : AbstractSearchProvider(Query)
{
    public override Repository Repository => Query.Repository;

    public override IEnumerable<string> GetArguments()
    {
        yield return "log";
        yield return "--pretty=format:%h%x09%H%x09%an%x09%ad%x09%s";
        yield return "--date=iso";

        foreach (var argument in GetFilterArguments())
        {
            yield return argument;
        }

        foreach (var argument in BranchArguments)
        {
            yield return argument;
        }
    }

    public override IEnumerable<string> GetCountArguments()
    {
        yield return "rev-list";
        yield return "--count";

        foreach (var argument in GetFilterArguments())
        {
            yield return argument;
        }

        // unlike log, rev-list has no default revision
        foreach (var argument in RevisionArguments(Query.Branch != Branch.Empty ? Query.Branch : "HEAD"))
        {
            yield return argument;
        }
    }

    public override bool TryParseCount(string text, out int count) => int.TryParse(text, out count);

    private IEnumerable<string> GetFilterArguments()
    {
        if (!string.IsNullOrEmpty(Query.Author))
        {
            yield return "--author=" + Query.Author;
        }

        if (!string.IsNullOrEmpty(Query.Expression))
        {
            yield return Query.IsRegex ? "--perl-regexp" : "--fixed-strings";
            yield return "--grep=" + Query.Expression;
        }

        if (!Query.IsCaseSensitive)
        {
            yield return "--regexp-ignore-case";
        }
    }

    protected override bool TryParseSearchResult(string text, [NotNullWhen(true)] out ISearchResult? searchResult)
    {
        searchResult = null;

        var parts = text.Split('\t', 5);

        if (parts.Length < 5)
            return false;

        var hash = parts[0];
        var longHash = parts[1];
        var author = parts[2];
        var message = parts[4];

        if (!DateTime.TryParse(parts[3], null, DateTimeStyles.RoundtripKind, out var date))
            return false;

        searchResult = new CommitMessageSearchResult(message, hash, longHash, author, date, Query);

        return true;
    }
}
