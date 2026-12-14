using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;

namespace GitCodeSearch.Search.Result;

/// <summary>
/// Counts the hits of a result list and the files and repositories they are in, kept up to date by its changes:
/// counting the whole list after every batch of results would take longer with every batch of a large search.
/// </summary>
public sealed class ResultCounts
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
                Add(result);
            return;
        }

        // a move changes neither list, a replace both
        if (change.Action == NotifyCollectionChangedAction.Move)
            return;

        foreach (var result in Items(change.OldItems))
            Remove(result);

        foreach (var result in Items(change.NewItems))
            Add(result);
    }

    private static IEnumerable<ISearchResult> Items(IList? items)
    {
        if (items == null)
            yield break;

        foreach (var item in items)
        {
            if (item is ISearchResult result)
                yield return result;
        }
    }

    private void Clear()
    {
        Hits = 0;
        files_.Clear();
        repositories_.Clear();
    }

    private void Add(ISearchResult result)
    {
        if (!IsHit(result))
            return;

        Hits++;
        Change(repositories_, GetRepository(result), 1);

        if (GetFile(result) is { } file)
            Change(files_, file, 1);
    }

    private void Remove(ISearchResult result)
    {
        if (!IsHit(result))
            return;

        Hits--;
        Change(repositories_, GetRepository(result), -1);

        if (GetFile(result) is { } file)
            Change(files_, file, -1);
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
