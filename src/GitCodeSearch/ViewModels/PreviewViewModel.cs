using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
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

    #region Blame

    /// <summary>
    /// Who changed the line of the hit last, null until it is read or when git cannot tell.
    /// </summary>
    public LineBlame? Blame
    {
        get;
        private set
        {
            SetField(ref field, value);
            RaisePropertyChanged(nameof(IsBlameVisible));
            RaisePropertyChanged(nameof(BlameHash));
            RaisePropertyChanged(nameof(BlameText));
            RaisePropertyChanged(nameof(BlameToolTip));
        }
    }

    public bool IsBlameVisible => Blame != null;

    /// <summary>
    /// The link to the commit; empty for a line which is not committed.
    /// </summary>
    public string BlameHash => Blame is { IsCommitted: true } blame ? blame.ShortHash : string.Empty;

    public string BlameText => Blame switch
    {
        null => string.Empty,
        { IsCommitted: false } => "Not committed yet",
        var blame => $"{blame.Author} · {LineBlame.Ago(blame.Date, DateTimeOffset.Now)} · {blame.Summary}",
    };

    public string BlameToolTip => Blame switch
    {
        null => string.Empty,
        { IsCommitted: false } => $"Line {SearchResult.Line} was changed in the working tree and is not committed yet.",
        var blame => $"Line {SearchResult.Line} was changed last in {blame.Hash}\n"
            + $"{blame.Author} <{blame.AuthorMail}>, {blame.Date:yyyy-MM-dd HH:mm zzz}\n{blame.Summary}\n\nClick the hash to open the commit in the remote repository.",
    };

    /// <summary>
    /// Opens the commit of the blame in the remote repository.
    /// </summary>
    public ICommand ShowBlameCommitCommand => field ??= new RelayCommand(async () =>
    {
        if (Blame is not { IsCommitted: true } blame)
            return;

        var remote = await SearchResult.Query.GetRemoteRepositoryAsync()
            .ConfigureAwait(true);
        SearchViewModel.OpenRemoteUrl(remote?.GetCommitUrl(blame.Hash), SearchResult.Query.Repository);
    });

    /// <summary>
    /// Reads the blame of the hit; started when the preview is created, the preview is shown without waiting for it.
    /// </summary>
    public async Task LoadBlameAsync(CancellationToken cancellationToken)
    {
        LineBlame? blame;
        try
        {
            blame = await SearchResult.GetBlameAsync(cancellationToken)
                .ConfigureAwait(true);
        }
        // like the preview itself: git which cannot run, e.g. in a repository folder which is gone, leaves no blame, not an error box
        catch (Exception e) when (GitProcess.IsGitFailure(e))
        {
            Debug.WriteLine(e);
            return;
        }

        if (!cancellationToken.IsCancellationRequested)
            Blame = blame;
    }

    #endregion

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
