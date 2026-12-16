using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;

namespace GitCodeSearch.Search.Result;

/// <summary>
/// Counts the hits of a result list and the files and repositories they are in, kept up to date by its changes:
/// counting the whole list after every batch of results would take longer with every batch of a large search.
/// </summary>
internal sealed class ResultCounts
{
    private readonly Dictionary<(string Repository, string Path), int> files_ = [];
    private readonly Dictionary<string, int> repositories_ = [];

    /// <summary>
    /// Lines of files and commits, not the messages such as errors or inactive repositories.
    /// </summary>
    public int Hits { get; private set; }

    public int Files => files_.Count;

    public int Repositories => repositories_.Count;

    public static bool IsHit(ISearchResult result) => result is FileContentSearchResult or CommitMessageSearchResult;

    /// <summary>
    /// Applies a change of the list; a reset (e.g. Clear) counts <paramref name="results"/>, the list after it, again.
    /// </summary>
    public void Apply(NotifyCollectionChangedEventArgs change, IEnumerable<ISearchResult> results)
    {
        if (change.Action == NotifyCollectionChangedAction.Reset)
        {
            Clear();
            foreach (var result in results)
                Count(result, 1);
            return;
        }

        // a move changes neither list, a replace both
        if (change.Action == NotifyCollectionChangedAction.Move)
            return;

        foreach (var result in change.OldItems?.OfType<ISearchResult>() ?? [])
            Count(result, -1);

        foreach (var result in change.NewItems?.OfType<ISearchResult>() ?? [])
            Count(result, 1);
    }

    private void Clear()
    {
        Hits = 0;
        files_.Clear();
        repositories_.Clear();
    }

    /// <param name="change">1 for a result added, -1 for one removed.</param>
    private void Count(ISearchResult result, int change)
    {
        if (!IsHit(result))
            return;

        Hits += change;
        Change(repositories_, GetRepository(result), change);

        if (GetFile(result) is { } file)
            Change(files_, file, change);
    }

    private static void Change<TKey>(Dictionary<TKey, int> counts, TKey key, int change) where TKey : notnull
    {
        int count = counts.GetValueOrDefault(key) + change;

        if (count > 0)
            counts[key] = count;
        else
            counts.Remove(key);
    }

    private static string GetRepository(ISearchResult result) => result switch
    {
        FileContentSearchResult file => file.Query.Repository.Path,
        CommitMessageSearchResult commit => commit.Query.Repository.Path,
        _ => string.Empty
    };

    /// <summary>
    /// Null for a commit, which is in no file.
    /// </summary>
    private static (string, string)? GetFile(ISearchResult result) => result switch
    {
        FileContentSearchResult file => (file.Query.Repository.Path, file.Path),
        CodeHistorySearchResult history => (history.Query.Repository.Path, history.Path),
        _ => null
    };
}
