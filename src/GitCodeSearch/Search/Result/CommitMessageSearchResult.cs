using GitCodeSearch.Model;
using System.Threading.Tasks;
using System;

namespace GitCodeSearch.Search.Result;

internal record CommitMessageSearchResult(string Message, string Hash, string LongHash, string Author, DateTime DateTime,
        CommitMessageSearchQuery Query) : ISearchResult
{
    /// <summary>
    /// Null when the remote has no web page.
    /// </summary>
    public async Task<string?> GetCommitRemotePathAsync()
    {
        return await Query.GetRemoteRepositoryAsync().ConfigureAwait(false) is { } remote ? GetCommitRemotePath(remote) : null;
    }

    public string GetCommitRemotePath(RemoteRepository remote) => remote.GetCommitUrl(Hash);

    override public string ToString() => $"{Hash};{Author};{DateTime:yyyy-MM-dd HH:mm:ss};{Message}";
}
