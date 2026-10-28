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
