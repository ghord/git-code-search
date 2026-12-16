using GitCodeSearch.Search.Result;
using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace GitCodeSearch.ViewModels;

internal class PreviewViewModel(FileContentSearchResult searchResult,
    string content,
    IReadOnlyList<FileContentSearchResult> hits,
    Action<int> navigate) : ViewModelBase
{
    public FileContentSearchResult SearchResult { get; } = searchResult;
    public string Content { get; } = content;

    /// <summary>
    /// Results of the same search in the same file, sorted by line.
    /// </summary>
    public IReadOnlyList<FileContentSearchResult> Hits { get; } = hits;

    public int HitIndex { get; } = IndexOf(hits, searchResult);
    public int HitCount => Hits.Count;
    public string HitCounter => HitIndex < 0 ? $"{HitCount} hits in file" : $"Hit {HitIndex + 1} of {HitCount} in file";

    public ICommand NextHitCommand { get; } = new RelayCommand(() => navigate(1));
    public ICommand PreviousHitCommand { get; } = new RelayCommand(() => navigate(-1));

    public bool SharesContentWith(PreviewViewModel? other) => other != null && SharesContentWith(other.SearchResult);

    /// <summary>
    /// True for a result in the same file found by the same run of the search, whose content is the one read for this preview.
    /// A new search reads the file again: it may have changed since, and the lines of its results are those of the new content.
    /// Every run creates its own queries, so the same query object means the same run.
    /// </summary>
    public bool SharesContentWith(FileContentSearchResult other)
    {
        return ReferenceEquals(other.Query, SearchResult.Query)
            && string.Equals(other.FullPath, SearchResult.FullPath, StringComparison.OrdinalIgnoreCase);
    }

    private static int IndexOf(IReadOnlyList<FileContentSearchResult> hits, FileContentSearchResult searchResult)
    {
        for (int i = 0; i < hits.Count; i++)
        {
            if (ReferenceEquals(hits[i], searchResult))
                return i;
        }
        return -1;
    }
}
