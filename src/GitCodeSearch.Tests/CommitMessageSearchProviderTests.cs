using GitCodeSearch.Search.Provider;
using GitCodeSearch.Search.Result;
using System;

namespace GitCodeSearch.Tests;

public class CommitMessageSearchProviderTests
{
    [Fact]
    public void ParsesLine()
    {
        var provider = new CommitMessageSearchProvider(TestData.CommitMessageQuery());

        Assert.True(provider.TryParseSearchResult("abc1234\tabc1234ffff\tJan Kowalski\t2026-11-16 12:00:00 +0100\tFix: a\tb", out var searchResult));

        var result = Assert.IsType<CommitMessageSearchResult>(searchResult);
        Assert.Equal("abc1234", result.Hash);
        Assert.Equal("abc1234ffff", result.LongHash);
        Assert.Equal("Jan Kowalski", result.Author);
        Assert.Equal(new DateTime(2026, 11, 16), result.DateTime.Date);
        Assert.Equal("Fix: a\tb", result.Message);
    }

    [Theory]
    [InlineData("abc1234\tabc1234ffff\tJan\tnot a date\tFix")]
    [InlineData("abc1234\tabc1234ffff\tJan\t2026-11-16 12:00:00 +0100")]
    [InlineData("")]
    public void RejectsInvalidLine(string line)
    {
        var provider = new CommitMessageSearchProvider(TestData.CommitMessageQuery());

        Assert.False(provider.TryParseSearchResult(line, out _));
    }

    [Fact]
    public void BuildsArguments()
    {
        var provider = new CommitMessageSearchProvider(TestData.CommitMessageQuery("fix", "Jan", TestData.RemoteBranch));

        Assert.Equal(
            ["log", "--pretty=format:%h%x09%H%x09%an%x09%ad%x09%s", "--date=iso", "--author=Jan", "--fixed-strings", "--grep=fix", "--regexp-ignore-case", "--end-of-options", "origin/main"],
            provider.GetArguments());
    }

    [Fact]
    public void OmitsGrepForEmptyExpression()
    {
        var provider = new CommitMessageSearchProvider(TestData.CommitMessageQuery("", "Jan", isCaseSensitive: true));

        Assert.Equal(["log", "--pretty=format:%h%x09%H%x09%an%x09%ad%x09%s", "--date=iso", "--author=Jan"], provider.GetArguments());
    }

    [Fact]
    public void CountsFromHeadWithoutBranch()
    {
        var provider = new CommitMessageSearchProvider(TestData.CommitMessageQuery("fix", isRegex: true));

        Assert.Equal(["rev-list", "--count", "--perl-regexp", "--grep=fix", "--regexp-ignore-case", "--end-of-options", "HEAD"], provider.GetCountArguments());
    }

    [Fact]
    public void CountsInBranch()
    {
        var provider = new CommitMessageSearchProvider(TestData.CommitMessageQuery(branch: TestData.RemoteBranch, isCaseSensitive: true));

        Assert.Equal("origin/main", Assert.Single(provider.GetCountArguments(), a => a.StartsWith("origin")));
    }

    [Theory]
    [InlineData("42", true, 42)]
    [InlineData("x", false, 0)]
    public void ParsesCount(string line, bool expected, int expectedCount)
    {
        var provider = new CommitMessageSearchProvider(TestData.CommitMessageQuery());

        Assert.Equal(expected, provider.TryParseCount(line, out int count));
        Assert.Equal(expectedCount, count);
    }
}
