using GitCodeSearch.Model;
using GitCodeSearch.Search.Result;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace GitCodeSearch.Search.Provider;

public abstract class AbstractSearchProvider(SearchQuery query) : ISearchProvider
{
    public abstract Repository Repository { get; }
    public abstract IEnumerable<string> GetArguments();
    public abstract bool TryParseSearchResult(string text, [NotNullWhen(true)] out ISearchResult? searchResult);

    /// <summary>
    /// As UTF-8, the encoding of what git itself writes, e.g. commit messages.
    /// </summary>
    public virtual bool TryParseSearchResult(byte[] line, [NotNullWhen(true)] out ISearchResult? searchResult) =>
        TryParseSearchResult(System.Text.Encoding.UTF8.GetString(line), out searchResult);
    public abstract IEnumerable<string> GetCountArguments();
    public abstract bool TryParseCount(string text, out int count);

    public virtual bool TryParseErrorResult(string error, [NotNullWhen(true)] out ISearchResult? errorResult)
    {
        if (error.StartsWith("fatal: unable to resolve revision") || error.StartsWith("fatal: ambiguous argument") || error.StartsWith("fatal: bad revision"))
        {
            errorResult = new MissingBranchRepositorySearchResult(query);
            return Settings.Current.WarnOnMissingBranch;
        }
        else if(string.IsNullOrEmpty(error))
        {
            errorResult = null;
            return false;
        }
        else
        {
            errorResult = new ErrorSearchResult(query, error.Trim());
            return true;
        }

    }
}
