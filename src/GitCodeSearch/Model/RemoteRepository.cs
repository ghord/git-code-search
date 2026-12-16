using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace GitCodeSearch.Model;

/// <summary>
/// The web page of a remote repository, made from the address git fetches it from.
/// </summary>
/// <param name="WebUrl">The repository page, e.g. "https://github.com/org/repo", without user name, password or ".git".</param>
/// <param name="IsGitLab">GitLab puts "-/" before the commit and file pages.</param>
internal partial record RemoteRepository(string WebUrl, bool IsGitLab)
{
    /// <summary>
    /// Returns null when the remote has no web page: a local path, a file:// address, or no address at all.
    /// Accepts http(s) addresses, which may hold a user name and password or token, and SSH ones, also the "git@host:org/repo" form.
    /// </summary>
    public static RemoteRepository? FromRemoteUrl(string? remoteUrl)
    {
        string url = remoteUrl?.Trim() ?? string.Empty;

        if (url.Length == 0)
            return null;

        string scheme, authority, path;

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ssh" or "git" or "git+ssh" or "ssh+git")
        {
            bool isWeb = uri.Scheme is "http" or "https";

            // the port of an SSH or git address is not the port of the web server
            scheme = uri.Scheme == "http" ? "http" : "https";
            authority = isWeb && !uri.IsDefaultPort ? $"{uri.Host}:{uri.Port}" : uri.Host;
            path = uri.AbsolutePath;
        }
        else if (ScpLikeUrl().Match(url) is { Success: true } match && match.Groups["host"].Length > 1)
        {
            // a single letter is a Windows drive, as in "C:/repo"
            scheme = "https";
            authority = match.Groups["host"].Value;
            path = "/" + EscapePath(match.Groups["path"].Value);
        }
        else
        {
            return null;
        }

        path = path.TrimEnd('/');
        if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            path = path[..^4].TrimEnd('/');

        if (path.Length == 0)
            return null;

        bool isGitLab = authority.Contains("gitlab", StringComparison.OrdinalIgnoreCase)
            || path.Split('/').Contains("gitlab", StringComparer.OrdinalIgnoreCase);

        return new RemoteRepository($"{scheme}://{authority}{path}", isGitLab);
    }

    private string Pages => IsGitLab ? $"{WebUrl}/-" : WebUrl;

    public string GetCommitUrl(string hash) => $"{Pages}/commit/{Uri.EscapeDataString(hash)}";

    /// <param name="revision">A branch name (without the remote) or a commit hash.</param>
    /// <param name="line">The line to show, 0 for none.</param>
    public string GetFileUrl(string revision, string path, int line = 0) =>
        $"{Pages}/blob/{EscapePath(revision)}/{EscapePath(path)}{(line > 0 ? $"#L{line}" : string.Empty)}";

    /// <summary>
    /// Escapes every part of a path, e.g. a space or a '#', and keeps the '/' between them; a branch name can have them too.
    /// </summary>
    private static string EscapePath(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    /// <summary>
    /// "[user@]host:path", the SSH address form git accepts without "ssh://"; the path must not start with "//" (that is a URL).
    /// </summary>
    [GeneratedRegex(@"^(?:[^@/\\]+@)?(?<host>[^:/\\@]+):(?!//)(?<path>[^\\]+)$")]
    private static partial Regex ScpLikeUrl();
}
