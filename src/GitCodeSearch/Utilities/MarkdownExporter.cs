using GitCodeSearch.Model;
using GitCodeSearch.Search;
using GitCodeSearch.Search.Result;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Writes search results as Markdown, a table per repository with links to the files and commits in the remote service.
/// </summary>
[SuppressMessage("Performance", "CA1849:Call async methods when in an async method",
    Justification = "GetFileRemotePath and GetCommitRemotePath only build the address from the remote resolved once per repository; " +
        "their Async versions would resolve it with git again for every result.")]
internal class MarkdownExporter
{
    private const int MaxCodeLength = 200;

    private readonly Dictionary<SearchQuery, Task<Remote?>> remotes_ = [];
    private readonly StringBuilder builder_ = new();

    private record Remote(Branch Branch, RemoteRepository Repository);

    private MarkdownExporter()
    {
    }

    public static async Task<string> ExportAsync(string search, string author, IReadOnlyList<ISearchResult> results)
    {
        var exporter = new MarkdownExporter();
        await exporter.WriteAsync(search, author, results)
            .ConfigureAwait(false);
        return exporter.builder_.ToString();
    }

    private async Task WriteAsync(string search, string author, IReadOnlyList<ISearchResult> results)
    {
        var groups = results.GroupBy(GetRepository).ToList();
        int count = results.Count(r => r is FileContentSearchResult or CommitMessageSearchResult);

        builder_.AppendLine(string.IsNullOrEmpty(search) ? "# Search results" : $"# Search results for {CodeSpan(search)}");
        builder_.AppendLine();

        if (!string.IsNullOrEmpty(author))
            builder_.AppendLine(CultureInfo.InvariantCulture, $"- Author: {Escape(author)}");

        if (GetQuery(results.Count > 0 ? results[0] : null) is SearchQuery query)
            builder_.AppendLine(CultureInfo.InvariantCulture, $"- Branch: {Escape(query.Branch)}");

        builder_.AppendLine(CultureInfo.InvariantCulture, $"- Results: {count} in {groups.Count} {(groups.Count == 1 ? "repository" : "repositories")}");
        builder_.AppendLine(CultureInfo.InvariantCulture, $"- Exported: {DateTime.Now:yyyy-MM-dd HH:mm}");
        builder_.AppendLine();

        foreach (var group in groups)
        {
            builder_.AppendLine(CultureInfo.InvariantCulture, $"## {Escape(group.Key?.Name ?? "Other")}");
            builder_.AppendLine();

            var otherResults = group.Where(r => r is not FileContentSearchResult and not CommitMessageSearchResult).ToList();

            foreach (var result in otherResults)
            {
                builder_.AppendLine(CultureInfo.InvariantCulture, $"- {Escape(result.ToString() ?? string.Empty)}");
            }

            // without the blank line a following table would continue the list
            if (otherResults.Count > 0)
                builder_.AppendLine();

            await WriteTableAsync(group.OfType<FileContentSearchResult>().ToList())
                .ConfigureAwait(false);
            await WriteTableAsync(group.OfType<CodeHistorySearchResult>().ToList())
                .ConfigureAwait(false);
            await WriteTableAsync(group.OfType<CommitMessageSearchResult>().Where(r => r is not CodeHistorySearchResult).ToList())
                .ConfigureAwait(false);
        }
    }

    private async Task WriteTableAsync(List<FileContentSearchResult> results)
    {
        if (results.Count == 0)
            return;

        builder_.AppendLine("| File | Line | Code |");
        builder_.AppendLine("| --- | ---: | --- |");

        foreach (var result in results)
        {
            var remote = await GetRemoteAsync(result.Query)
                .ConfigureAwait(false);
            string? url = remote == null ? null : result.GetFileRemotePath(remote.Repository, remote.Branch);

            builder_.AppendLine(CultureInfo.InvariantCulture, $"| {Link(result.Path, url)} | {result.Line} | {CodeSpan(result.Text)} |");
        }

        builder_.AppendLine();
    }

    private async Task WriteTableAsync(List<CodeHistorySearchResult> results)
    {
        if (results.Count == 0)
            return;

        builder_.AppendLine("| Commit | Date | Author | Change | File | Message |");
        builder_.AppendLine("| --- | --- | --- | :---: | --- | --- |");

        foreach (var result in results)
        {
            var remote = await GetRemoteAsync(result.Query)
                .ConfigureAwait(false);
            string? commitUrl = remote == null ? null : result.GetCommitRemotePath(remote.Repository);
            string? fileUrl = remote == null ? null : result.GetFileRemotePath(remote.Repository);

            builder_.AppendLine(CultureInfo.InvariantCulture, $"| {Link(result.Hash, commitUrl)} | {result.DateTime:yyyy-MM-dd HH:mm} | {Escape(result.Author)} " +
                $"| {result.ChangeTypeSymbol} | {Link(result.Path, fileUrl)} | {Escape(result.Message)} |");
        }

        builder_.AppendLine();
    }

    private async Task WriteTableAsync(List<CommitMessageSearchResult> results)
    {
        if (results.Count == 0)
            return;

        builder_.AppendLine("| Commit | Date | Author | Message |");
        builder_.AppendLine("| --- | --- | --- | --- |");

        foreach (var result in results)
        {
            var remote = await GetRemoteAsync(result.Query)
                .ConfigureAwait(false);
            string? url = remote == null ? null : result.GetCommitRemotePath(remote.Repository);

            builder_.AppendLine(CultureInfo.InvariantCulture, $"| {Link(result.Hash, url)} | {result.DateTime:yyyy-MM-dd HH:mm} | {Escape(result.Author)} | {Escape(result.Message)} |");
        }

        builder_.AppendLine();
    }

    /// <summary>
    /// Resolved once per repository, resolving it for every result would run git several times per result.
    /// </summary>
    private Task<Remote?> GetRemoteAsync(SearchQuery query)
    {
        if (!remotes_.TryGetValue(query, out var remote))
        {
            remote = ResolveRemoteAsync(query);
            remotes_[query] = remote;
        }

        return remote;
    }

    /// <summary>
    /// Returns null when the remote has no web page (no remote or a local path), its links would not open.
    /// </summary>
    private static async Task<Remote?> ResolveRemoteAsync(SearchQuery query)
    {
        Branch branch = await query.ResolveRemoteBranchAsync()
            .ConfigureAwait(false);
        return await query.GetRemoteRepositoryAsync(branch).ConfigureAwait(false) is { } repository ? new Remote(branch, repository) : null;
    }

    private static Repository? GetRepository(ISearchResult result) => result switch
    {
        InactiveRepositorySearchResult inactive => inactive.Repository,
        _ => GetQuery(result)?.Repository
    };

    private static SearchQuery? GetQuery(ISearchResult? result) => result switch
    {
        FileContentSearchResult fileContent => fileContent.Query,
        CommitMessageSearchResult commit => commit.Query,
        MissingBranchRepositorySearchResult missingBranch => missingBranch.Query,
        BinaryFileSearchResult binaryFile => binaryFile.Query,
        ErrorSearchResult error => error.Query,
        _ => null
    };

    private static string Link(string text, string? url) => url == null ? Escape(text) : $"[{Escape(text)}]({LinkDestination(url)})";

    /// <summary>
    /// The links are escaped already (the file path, the branch), only the repository address may still have
    /// characters which end a Markdown link destination.
    /// </summary>
    private static string LinkDestination(string url) => url
        .Replace(" ", "%20", StringComparison.Ordinal)
        .Replace("(", "%28", StringComparison.Ordinal)
        .Replace(")", "%29", StringComparison.Ordinal)
        .Replace("<", "%3C", StringComparison.Ordinal)
        .Replace(">", "%3E", StringComparison.Ordinal);

    private static string Escape(string text)
    {
        var escaped = new StringBuilder(text.Length);

        foreach (char c in SingleLine(text))
        {
            if (c is '\\' or '`' or '*' or '_' or '[' or ']' or '<' or '>' or '|')
                escaped.Append('\\');

            escaped.Append(c);
        }

        return escaped.ToString();
    }

    /// <summary>
    /// The pipe has to be escaped even inside a code span, otherwise it ends the table cell.
    /// </summary>
    private static string CodeSpan(string text)
    {
        string code = SingleLine(text).Trim();

        if (code.Length == 0)
            return string.Empty;

        if (code.Length > MaxCodeLength)
            code = code[..MaxCodeLength] + "…";

        code = code.Replace("|", "\\|", StringComparison.Ordinal);

        return code.Contains('`', StringComparison.Ordinal) ? $"`` {code} ``" : $"`{code}`";
    }

    private static string SingleLine(string text) => text.ReplaceLineEndings(" ");
}
