using GitCodeSearch.Utilities;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using GitCodeSearch.Model;

namespace GitCodeSearch.Search.Result;

/// <param name="TrimmedLength">Number of leading white space characters removed from <paramref name="Text"/>, <paramref name="Column"/> counts them.</param>
public record FileContentSearchResult(string Text, string Path, int Line, int Column, int Length, FileContentSearchQuery Query, int TrimmedLength = 0) : ISearchResult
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
    public FileType FileType { get; } = GetFileType(Path);

    public async Task<string> GetFileRemotePathAsync()
    {
        Branch remoteBranch = await Query.ResolveRemoteBranchAsync();
        string repositoryUrl = await Query.GetRemoteUrlAsync(remoteBranch);
        return GetFileRemotePath(repositoryUrl, remoteBranch);
    }

    public string GetFileRemotePath(string repositoryUrl, Branch remoteBranch) => $@"{repositoryUrl}/blob/{remoteBranch.Name}/{Path}";

    public async Task<string> GetFileContentAsync(CancellationToken token)
    {
        if (Query.Branch == Branch.Empty && File.Exists(FullPath))
        {
            return await File.ReadAllTextAsync(FullPath, token);
        }

        string branch = Query.Branch == Branch.Empty ? "HEAD" : Query.Branch;
        return await GitProcess.RunAsync(Query.Repository, ["show", $"{branch}:{Path}"], token);
    }

    public override string ToString() => $"\"{FullPath}\":{Line}:{Column} {Text}";

    internal static FileType GetFileType(string path)
    {
        var extension = System.IO.Path.GetExtension(path).ToLower();
        return extension switch
        {
            ".cs" => FileType.Cs,
            ".csproj" => FileType.Csproj,
            ".xml" => FileType.Xml,
            ".props" => FileType.Xml,
            ".json" => FileType.Json,
            ".yaml" => FileType.Yaml,
            ".js" => FileType.Js,
            ".ts" => FileType.Ts,
            ".css" => FileType.Css,
            ".htm" => FileType.Html,
            ".html" => FileType.Html,
            ".sql" => FileType.Sql,
            _ => FileType.None,
        };
    }
}

