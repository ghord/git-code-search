using GitCodeSearch.Model;
using GitCodeSearch.Search;
using System;

namespace GitCodeSearch.Tests;

internal static class TestData
{
    public static readonly Repository Repository = new(@"C:\repo", true);

    public static readonly Branch RemoteBranch = new("origin/main");

    /// <summary>
    /// How long a test waits for the real git, far more than it takes.
    /// </summary>
    public static readonly TimeSpan GitTimeout = TimeSpan.FromSeconds(30);

    public static FileContentSearchQuery FileContentQuery(string expression = "foo", string pattern = "*", Branch? branch = null,
        bool isCaseSensitive = false, bool isRegex = false, bool isWholeWord = false, Repository? repository = null) =>
        new(expression, pattern, branch ?? Branch.Empty, repository ?? Repository, isCaseSensitive, isRegex, isWholeWord);

    public static CommitMessageSearchQuery CommitMessageQuery(string expression = "fix", string author = "", Branch? branch = null,
        bool isCaseSensitive = false, bool isRegex = false, Repository? repository = null) =>
        new(expression, author, branch ?? Branch.Empty, repository ?? Repository, isCaseSensitive, isRegex);

    public static CodeHistorySearchQuery CodeHistoryQuery(string expression = "foo", string author = "", string pattern = "*", Branch? branch = null,
        bool isCaseSensitive = false, bool isRegex = false, Repository? repository = null) =>
        new(expression, author, pattern, branch ?? Branch.Empty, repository ?? Repository, isCaseSensitive, isRegex);
}
