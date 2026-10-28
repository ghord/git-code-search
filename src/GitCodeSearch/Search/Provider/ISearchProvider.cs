using GitCodeSearch.Model;
using GitCodeSearch.Search.Result;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace GitCodeSearch.Search.Provider;

public interface ISearchProvider
{
    Repository Repository { get; }

    IEnumerable<string> GetArguments();
    bool TryParseSearchResult(string text, [NotNullWhen(true)] out ISearchResult? searchResult);
    bool TryParseErrorResult(string error, [NotNullWhen(true)] out ISearchResult? errorResult);

    /// <summary>
    /// Arguments of a git command which only counts the results instead of listing them.
    /// </summary>
    IEnumerable<string> GetCountArguments();

    /// <summary>
    /// Parses a line of the <see cref="GetCountArguments"/> output into the number of results it represents.
    /// </summary>
    bool TryParseCount(string text, out int count);
}
