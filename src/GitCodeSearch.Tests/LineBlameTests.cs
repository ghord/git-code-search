using GitCodeSearch.Search.Result;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Tests;

public class LineBlameTests
{
    private const string Committed = """
        4bf983dede363319e83ef3a5e6fd3fe1a41eec5e 8 8 1
        author Michał Bajorek
        author-mail <michal@example.com>
        author-time 1797238034
        author-tz +0100
        committer Michał Bajorek
        committer-mail <michal@example.com>
        committer-time 1797238034
        committer-tz +0100
        summary Generate the P/Invoke code with LibraryImport
        previous 9ef103f9d9307adcee742172b3cc991077d184ab src/a.cs
        filename src/a.cs
        	internal class PreviewViewModel(
        """;

    [Fact]
    public void ParsesTheCommitOfTheLine()
    {
        var blame = LineBlame.Parse(Committed.Replace("\n", "\r\n", StringComparison.Ordinal));

        Assert.NotNull(blame);
        Assert.Equal("4bf983dede363319e83ef3a5e6fd3fe1a41eec5e", blame.Hash);
        Assert.Equal("4bf983d", blame.ShortHash);
        Assert.Equal("Michał Bajorek", blame.Author);
        Assert.Equal("michal@example.com", blame.AuthorMail);
        Assert.Equal("Generate the P/Invoke code with LibraryImport", blame.Summary);
        Assert.Equal(TimeSpan.FromHours(1), blame.Date.Offset);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1797238034), blame.Date);
        Assert.True(blame.IsCommitted);
    }

    [Fact]
    public void RecognizesALineWhichIsNotCommitted()
    {
        var blame = LineBlame.Parse("""
            0000000000000000000000000000000000000000 113 113 1
            author Not Committed Yet
            author-mail <not.committed.yet>
            author-time 1797490033
            author-tz -0530
            summary Version of README.md from README.md
            filename README.md
            	x
            """);

        Assert.NotNull(blame);
        Assert.False(blame.IsCommitted);
        Assert.Equal(new TimeSpan(-5, -30, 0), blame.Date.Offset);
    }

    [Theory]
    [InlineData("")]
    [InlineData("fatal: no such path 'x' in HEAD")]
    [InlineData("4bf983dede363319e83ef3a5e6fd3fe1a41eec5e 8 8 1\nauthor Someone")]
    public void ReturnsNullForNoBlame(string output)
    {
        Assert.Null(LineBlame.Parse(output));
    }

    [Theory]
    [InlineData(0, "just now")]
    [InlineData(1, "1 minute ago")]
    [InlineData(59, "59 minutes ago")]
    [InlineData(60, "1 hour ago")]
    [InlineData(60 * 24 * 3, "3 days ago")]
    [InlineData(60 * 24 * 65, "2 months ago")]
    [InlineData(60 * 24 * 800, "2 years ago")]
    public void TellsHowLongAgo(int minutes, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(expected, LineBlame.Ago(now.AddMinutes(-minutes), now));
    }

    [Fact]
    public void BlamesTheWorkingTreeOrTheBranch()
    {
        Assert.Equal(["blame", "--porcelain", "-L", "8,8", "--", "src/a.cs"], FileContentSearchResult.BlameArguments("", "src/a.cs", 8));
        Assert.Equal(["blame", "--porcelain", "-L", "8,8", "origin/main", "--", "src/a.cs"], FileContentSearchResult.BlameArguments("origin/main", "src/a.cs", 8));
    }

    [Fact]
    public async Task BlamesALineOfARepository()
    {
        using var repository = new TemporaryGitRepository();
        repository.Commit("a.txt", "first\nsecond\n");
        // a line changed after the commit is not committed in the working tree
        System.IO.File.WriteAllText(System.IO.Path.Combine(repository.Path, "a.txt"), "first\nchanged\n");

        var committed = await new FileContentSearchResult("first", "a.txt", 1, 1, 5, TestData.FileContentQuery(repository: repository.Repository))
            .GetBlameAsync(CancellationToken.None);
        var changed = await new FileContentSearchResult("changed", "a.txt", 2, 1, 7, TestData.FileContentQuery(repository: repository.Repository))
            .GetBlameAsync(CancellationToken.None);

        Assert.NotNull(committed);
        Assert.True(committed.IsCommitted);
        Assert.Equal("Add a.txt", committed.Summary);
        Assert.Equal("Test", committed.Author);
        Assert.NotNull(changed);
        Assert.False(changed.IsCommitted);
    }
}
