using GitCodeSearch.Utilities;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using GitCodeSearch.Model;

namespace GitCodeSearch.Search.Result;

/// <param name="TrimmedLength">Number of leading white space characters removed from <paramref name="Text"/>, <paramref name="Column"/> counts them.</param>
internal record FileContentSearchResult(string Text, string Path, int Line, int Column, int Length, FileContentSearchQuery Query, int TrimmedLength = 0) : ISearchResult
{
    private int MatchStart => System.Math.Clamp(Column - 1 - TrimmedLength, 0, Text.Length);
    private int MatchEnd => System.Math.Clamp(MatchStart + Length, MatchStart, Text.Length);

    /// <summary>
    /// The line split around the match, so the list can highlight it.
    /// </summary>
    public string TextBeforeMatch => Text[..MatchStart];
    public string MatchText => Text[MatchStart..MatchEnd];
    public string TextAfterMatch => Text[MatchEnd..];

    public string Expression => Query.Expression;
    public string ShortPath { get; } = System.IO.Path.GetFileName(Path);
    public string FullPath => System.IO.Path.Combine(Query.Repository.Path, Path);

    /// <summary>
    /// The file at the line of the result in the remote branch; null when the remote has no web page.
    /// </summary>
    public async Task<string?> GetFileRemotePathAsync()
    {
        Branch remoteBranch = await Query.ResolveRemoteBranchAsync()
            .ConfigureAwait(false);
        return await Query.GetRemoteRepositoryAsync(remoteBranch).ConfigureAwait(false) is { } remote ? GetFileRemotePath(remote, remoteBranch) : null;
    }

    public string GetFileRemotePath(RemoteRepository remote, Branch remoteBranch) => remote.GetFileUrl(remoteBranch.Name, Path, Line);

    public async Task<string> GetFileContentAsync(CancellationToken token)
    {
        // decoded like the lines of the results, so the columns of the hits fit; see TextDecoding
        if (Query.Branch == Branch.Empty && File.Exists(FullPath))
        {
            return TextDecoding.DecodeFile(await File.ReadAllBytesAsync(FullPath, token)
                .ConfigureAwait(false));
        }

        string branch = Query.Branch == Branch.Empty ? "HEAD" : Query.Branch;
        return await GitProcess.ReadFileAsync(Query.Repository, branch, Path, token)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Who changed the line of the result last: in the searched branch, or in the working tree, where a changed line is not committed yet.
    /// Null when git cannot tell, e.g. for a file which is not tracked.
    /// </summary>
    public async Task<LineBlame?> GetBlameAsync(CancellationToken cancellationToken)
    {
        // the same version as the preview: the working tree, or HEAD for a file which is gone from it, see GetFileContentAsync
        // blame reads "--end-of-options" as the revision, so a revision which looks like an option is not passed at all
        string revision = Query.Branch != Branch.Empty ? Query.Branch
            : File.Exists(FullPath) ? string.Empty
            : "HEAD";
        if (revision.StartsWith('-'))
            return null;

        var (output, _) = await GitProcess.RunWithErrorAsync(Query.Repository, BlameArguments(revision, Path, Line), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return LineBlame.Parse(output);
    }

    internal static string[] BlameArguments(string revision, string path, int line) =>
        string.IsNullOrEmpty(revision)
            ? ["blame", "--porcelain", "-L", $"{line},{line}", "--", path]
            : ["blame", "--porcelain", "-L", $"{line},{line}", revision, "--", path];

    public override string ToString() => $"\"{FullPath}\":{Line}:{Column} {Text}";
}

