using GitCodeSearch.Search.Provider;
using GitCodeSearch.Search.Result;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace GitCodeSearch.Tests;

internal static class SearchProviderExtensions
{
    /// <summary>
    /// Parses a line of output written as text, the way git writes it in UTF-8; the search reads the bytes.
    /// </summary>
    public static bool TryParseSearchResult(this ISearchProvider provider, string line, [NotNullWhen(true)] out ISearchResult? searchResult) =>
        provider.TryParseSearchResult(Encoding.UTF8.GetBytes(line), out searchResult);
}
