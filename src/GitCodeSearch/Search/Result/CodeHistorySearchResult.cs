using System;
using System.Threading.Tasks;

namespace GitCodeSearch.Search.Result;

public enum FileChangeType
{
    Added,
    Modified,
    Deleted,
    Renamed,
    Other
}

public record CodeHistorySearchResult(string Message, string Hash, string LongHash, string ParentHash, string Author, DateTime DateTime,
        FileChangeType ChangeType, string Path, CodeHistorySearchQuery HistoryQuery)
    : CommitMessageSearchResult(Message, Hash, LongHash, Author, DateTime, HistoryQuery)
{
    public string ChangeTypeSymbol => ChangeType switch
    {
        FileChangeType.Added => "+",
        FileChangeType.Deleted => "-",
        FileChangeType.Renamed => "R",
        FileChangeType.Modified => "M",
        _ => "?"
    };

    public string FullPath => System.IO.Path.Combine(Query.Repository.Path, Path);

    /// <summary>
    /// A deleted file no longer exists in the commit itself, so it is shown from the parent commit.
    /// </summary>
    public async Task<string> GetFileRemotePathAsync()
    {
        string repositoryUrl = await Query.GetRemoteUrlAsync();
        string revision = ChangeType == FileChangeType.Deleted && !string.IsNullOrEmpty(ParentHash) ? ParentHash : LongHash;
        string blob = repositoryUrl.Contains("/gitlab/") ? "-/blob" : "blob";

        return $"{repositoryUrl}/{blob}/{revision}/{Path}";
    }

    public override string ToString() => $"{Hash};{Author};{DateTime:yyyy-MM-dd HH:mm:ss};{ChangeTypeSymbol};{Path};{Message}";
}
