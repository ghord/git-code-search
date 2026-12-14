using GitCodeSearch.Model;
using GitCodeSearch.Search;
using GitCodeSearch.Search.Result;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Writes search results as Markdown, a table per repository with links to the files and commits in the remote service.
/// </summary>
public class MarkdownExporter
{
    private const int MaxCodeLength = 200;

    private readonly Dictionary<SearchQuery, Task<Remote?>> remotes_ = [];
    private readonly StringBuilder builder_ = new();

    private record Remote(Branch Branch, string Url);

    private MarkdownExporter()
    {
    }

    public static async Task<string> ExportAsync(string search, string author, IReadOnlyList<ISearchResult> results)
    {
        var exporter = new MarkdownExporter();
        await exporter.WriteAsync(search, author, results);
        return exporter.builder_.ToString();
    }

    private async Task WriteAsync(string search, string author, IReadOnlyList<ISearchResult> results)
    {
        var groups = results.GroupBy(GetRepository).ToList();
        int count = results.Count(r => r is FileContentSearchResult or CommitMessageSearchResult);

        builder_.AppendLine(string.IsNullOrEmpty(search) ? "# Search results" : $"# Search results for {CodeSpan(search)}");
        builder_.AppendLine();

        if (!string.IsNullOrEmpty(author))
            builder_.AppendLine($"- Author: {Escape(author)}");

        if (GetQuery(results.FirstOrDefault()) is SearchQuery query)
            builder_.AppendLine($"- Branch: {Escape(query.Branch)}");

        builder_.AppendLine($"- Results: {count} in {groups.Count} {(groups.Count == 1 ? "repository" : "repositories")}");
        builder_.AppendLine($"- Exported: {DateTime.Now:yyyy-MM-dd HH:mm}");
        builder_.AppendLine();

        foreach (var group in groups)
        {
            builder_.AppendLine($"## {Escape(group.Key?.Name ?? "Other")}");
            builder_.AppendLine();

            var otherResults = group.Where(r => r is not FileContentSearchResult and not CommitMessageSearchResult).ToList();

            foreach (var result in otherResults)
            {
                builder_.AppendLine($"- {Escape(result.ToString() ?? string.Empty)}");
            }

            // without the blank line a following table would continue the list
            if (otherResults.Count > 0)
                builder_.AppendLine();

            await WriteTableAsync(group.OfType<FileContentSearchResult>().ToList());
            await WriteTableAsync(group.OfType<CodeHistorySearchResult>().ToList());
            await WriteTableAsync(group.OfType<CommitMessageSearchResult>().Where(r => r is not CodeHistorySearchResult).ToList());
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
            var remote = await GetRemoteAsync(result.Query);
            string? url = remote == null ? null : $"{EncodeUrl(result.GetFileRemotePath(remote.Url, remote.Branch))}#L{result.Line}";

            builder_.AppendLine($"| {Link(result.Path, url)} | {result.Line} | {CodeSpan(result.Text)} |");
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
            var remote = await GetRemoteAsync(result.Query);
            string? commitUrl = remote == null ? null : EncodeUrl(result.GetCommitRemotePath(remote.Url));
            string? fileUrl = remote == null ? null : EncodeUrl(result.GetFileRemotePath(remote.Url));

            builder_.AppendLine($"| {Link(result.Hash, commitUrl)} | {result.DateTime:yyyy-MM-dd HH:mm} | {Escape(result.Author)} " +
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
            var remote = await GetRemoteAsync(result.Query);
            string? url = remote == null ? null : EncodeUrl(result.GetCommitRemotePath(remote.Url));

            builder_.AppendLine($"| {Link(result.Hash, url)} | {result.DateTime:yyyy-MM-dd HH:mm} | {Escape(result.Author)} | {Escape(result.Message)} |");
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
    /// Returns null when the remote is not a web address (no remote, SSH or a local path), its links would not open.
    /// </summary>
    private static async Task<Remote?> ResolveRemoteAsync(SearchQuery query)
    {
        Branch branch = await query.ResolveRemoteBranchAsync();
        string url = await query.GetRemoteUrlAsync(branch);

        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? new Remote(branch, url)
            : null;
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

    private static string Link(string text, string? url) => url == null ? Escape(text) : $"[{Escape(text)}]({url})";

    /// <summary>
    /// '%' is left as is, remote addresses can already be encoded.
    /// </summary>
    private static string EncodeUrl(string url) => url
        .Replace(" ", "%20")
        .Replace("#", "%23")
        .Replace("(", "%28")
        .Replace(")", "%29")
        .Replace("<", "%3C")
        .Replace(">", "%3E");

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

        code = code.Replace("|", "\\|");

        return code.Contains('`') ? $"`` {code} ``" : $"`{code}`";
    }

    private static string SingleLine(string text) => text.ReplaceLineEndings(" ");
}
