using GitCodeSearch.Search.Result;

namespace GitCodeSearch.ViewModels;

internal class DiffPreviewViewModel(CodeHistorySearchResult searchResult, string original, string modified) : ViewModelBase
{
    public CodeHistorySearchResult SearchResult { get; } = searchResult;
    public string Original { get; } = original;
    public string Modified { get; } = modified;
}
