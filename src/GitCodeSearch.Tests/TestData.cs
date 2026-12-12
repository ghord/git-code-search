using GitCodeSearch.Model;
using GitCodeSearch.Search;

namespace GitCodeSearch.Tests;

internal static class TestData
{
    public static readonly Repository Repository = new(@"C:\repo", true);

    public static readonly Branch RemoteBranch = new("origin/main");

    public static FileContentSearchQuery FileContentQuery(string expression = "foo", string pattern = "*", Branch? branch = null,
        bool isCaseSensitive = false, bool isRegex = false, bool isWholeWord = false) =>
        new(expression, pattern, branch ?? Branch.Empty, Repository, isCaseSensitive, isRegex, isWholeWord);

    public static CommitMessageSearchQuery CommitMessageQuery(string expression = "fix", string author = "", Branch? branch = null,
        bool isCaseSensitive = false, bool isRegex = false) =>
        new(expression, author, branch ?? Branch.Empty, Repository, isCaseSensitive, isRegex);

    public static CodeHistorySearchQuery CodeHistoryQuery(string expression = "foo", string author = "", string pattern = "*", Branch? branch = null,
        bool isCaseSensitive = false, bool isRegex = false) =>
        new(expression, author, pattern, branch ?? Branch.Empty, Repository, isCaseSensitive, isRegex);
}
