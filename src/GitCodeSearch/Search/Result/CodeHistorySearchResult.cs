using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using System;
using System.Threading;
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
        FileChangeType ChangeType, string Path, string OldPath, CodeHistorySearchQuery HistoryQuery)
    : CommitMessageSearchResult(Message, Hash, LongHash, Author, DateTime, HistoryQuery)
{
    public string ShortPath { get; } = System.IO.Path.GetFileName(Path);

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
    /// Null when the remote has no web page.
    /// </summary>
    public async Task<string?> GetFileRemotePathAsync() =>
        await Query.GetRemoteRepositoryAsync() is { } remote ? GetFileRemotePath(remote) : null;

    /// <summary>
    /// A deleted file no longer exists in the commit itself, so it is shown from the parent commit.
    /// </summary>
    public string GetFileRemotePath(RemoteRepository remote)
    {
        string revision = ChangeType == FileChangeType.Deleted && !string.IsNullOrEmpty(ParentHash) ? ParentHash : LongHash;
        return remote.GetFileUrl(revision, Path);
    }

    /// <summary>
    /// Returns the file before the commit (from the first parent) and after it; a missing side is returned as empty text.
    /// </summary>
    public async Task<(string Original, string Modified)> GetFileChangeAsync(CancellationToken cancellationToken)
    {
        var originalTask = ChangeType == FileChangeType.Added || string.IsNullOrEmpty(ParentHash)
            ? Task.FromResult(Array.Empty<byte>())
            : GitProcess.RunBytesAsync(Query.Repository, ["show", "--end-of-options", $"{ParentHash}:{OldPath}"], cancellationToken);

        var modifiedTask = ChangeType == FileChangeType.Deleted
            ? Task.FromResult(Array.Empty<byte>())
            : GitProcess.RunBytesAsync(Query.Repository, ["show", "--end-of-options", $"{LongHash}:{Path}"], cancellationToken);

        // in the encoding of the file, see TextDecoding
        return (TextDecoding.DecodeFile(await originalTask), TextDecoding.DecodeFile(await modifiedTask));
    }

    public override string ToString() => $"{Hash};{Author};{DateTime:yyyy-MM-dd HH:mm:ss};{ChangeTypeSymbol};{Path};{Message}";
}
