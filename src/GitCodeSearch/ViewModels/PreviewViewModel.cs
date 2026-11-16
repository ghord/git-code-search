using GitCodeSearch.Search.Result;
using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace GitCodeSearch.ViewModels;

public class PreviewViewModel : ViewModelBase
{
    public PreviewViewModel(FileContentSearchResult searchResult, string content, IReadOnlyList<FileContentSearchResult> hits, Action<int> navigate)
    {
        SearchResult = searchResult;
        Content = content;
        Hits = hits;
        HitIndex = IndexOf(hits, searchResult);
        NextHitCommand = new RelayCommand(() => navigate(1));
        PreviousHitCommand = new RelayCommand(() => navigate(-1));
    }

    public FileContentSearchResult SearchResult { get; }
    public string Content { get; }

    /// <summary>
    /// Results of the same search in the same file, sorted by line.
    /// </summary>
    public IReadOnlyList<FileContentSearchResult> Hits { get; }

    public int HitIndex { get; }
    public int HitCount => Hits.Count;
    public string HitCounter => HitIndex < 0 ? $"{HitCount} hits in file" : $"Hit {HitIndex + 1} of {HitCount} in file";

    public ICommand NextHitCommand { get; }
    public ICommand PreviousHitCommand { get; }

    public bool IsSameFile(PreviewViewModel? other) => other != null && IsSameFile(other.SearchResult);

    public bool IsSameFile(FileContentSearchResult other)
    {
        return other.Query.Branch.ToString() == SearchResult.Query.Branch.ToString()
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
