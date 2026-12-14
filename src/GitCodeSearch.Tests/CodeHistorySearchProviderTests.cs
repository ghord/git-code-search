using GitCodeSearch.Search.Provider;
using GitCodeSearch.Search.Result;
using System;
using System.Collections.Generic;

namespace GitCodeSearch.Tests;

public class CodeHistorySearchProviderTests
{
    private const string Header = "\x1e" + "abc1234\tabc1234ffff\tparent1 parent2\tJan Kowalski\t2026-11-16 12:00:00 +0100\tFix: a\tb";

    private static List<CodeHistorySearchResult> ParseAll(params string[] lines)
    {
        var provider = new CodeHistorySearchProvider(TestData.CodeHistoryQuery());
        List<CodeHistorySearchResult> results = [];

        foreach (var line in lines)
        {
            if (provider.TryParseSearchResult(line, out var result))
                results.Add(Assert.IsType<CodeHistorySearchResult>(result));
        }

        return results;
    }

    [Fact]
    public void HeaderGivesNoResult()
    {
        Assert.Empty(ParseAll(Header));
    }

    [Fact]
    public void FileLinesGetCommitOfHeader()
    {
        var results = ParseAll(Header, "M\tsrc/a.cs", "A\tsrc/b.cs", "D\tsrc/c.cs", "T\tsrc/d.cs");

        Assert.Equal(4, results.Count);
        Assert.Equal([FileChangeType.Modified, FileChangeType.Added, FileChangeType.Deleted, FileChangeType.Other], results.ConvertAll(r => r.ChangeType));
        Assert.Equal(["src/a.cs", "src/b.cs", "src/c.cs", "src/d.cs"], results.ConvertAll(r => r.Path));

        var result = results[0];
        Assert.Equal("abc1234", result.Hash);
        Assert.Equal("abc1234ffff", result.LongHash);
        Assert.Equal("Jan Kowalski", result.Author);
        Assert.Equal(new DateTime(2026, 11, 16), result.DateTime.Date);
        Assert.Equal("Fix: a\tb", result.Message);
        Assert.Equal("src/a.cs", result.OldPath);
    }

    [Fact]
    public void RenameKeepsOldAndNewPath()
    {
        var result = Assert.Single(ParseAll(Header, "R100\tsrc/old.cs\tsrc/new.cs"));

        Assert.Equal(FileChangeType.Renamed, result.ChangeType);
        Assert.Equal("src/new.cs", result.Path);
        Assert.Equal("src/old.cs", result.OldPath);
    }

    [Fact]
    public void MergeCommitUsesFirstParent()
    {
        var result = Assert.Single(ParseAll(Header, "M\tsrc/a.cs"));

        Assert.Equal("parent1", result.ParentHash);
    }

    [Fact]
    public void RootCommitHasNoParent()
    {
        var result = Assert.Single(ParseAll("\x1e" + "abc1234\tabc1234ffff\t\tJan\t2026-11-16 12:00:00 +0100\tInitial", "A\tsrc/a.cs"));

        Assert.Equal(string.Empty, result.ParentHash);
    }

    [Fact]
    public void ResultsFollowTheLatestHeader()
    {
        var results = ParseAll(Header, "M\tsrc/a.cs", "\x1e" + "def5678\tdef5678ffff\tparent3\tAnna\t2026-11-15 12:00:00 +0100\tOther", "M\tsrc/b.cs");

        Assert.Equal(["abc1234", "def5678"], results.ConvertAll(r => r.Hash));
    }

    [Theory]
    [InlineData("M\tsrc/a.cs")]
    [InlineData("")]
    public void RejectsLineWithoutHeader(string line)
    {
        Assert.Empty(ParseAll(line));
    }

    [Fact]
    public void RejectsEmptyAndShortLinesAfterHeader()
    {
        Assert.Empty(ParseAll(Header, "", "M"));
    }

    [Fact]
    public void InvalidHeaderDropsItsFiles()
    {
        Assert.Empty(ParseAll("\x1e" + "abc1234\tabc1234ffff\tparent1\tJan\tnot a date\tFix", "M\tsrc/a.cs"));
    }

    [Fact]
    public void IgnoresErrorTextStartingWithSeparator()
    {
        var provider = new CodeHistorySearchProvider(TestData.CodeHistoryQuery());

        Assert.False(provider.TryParseErrorResult(Header, out var errorResult));
        Assert.Null(errorResult);
    }

    [Theory]
    [InlineData("src/a.cs", true, 1)]
    [InlineData("", false, 0)]
    public void CountsFileLines(string line, bool expected, int expectedCount)
    {
        var provider = new CodeHistorySearchProvider(TestData.CodeHistoryQuery());

        Assert.Equal(expected, provider.TryParseCount(line, out int count));
        Assert.Equal(expectedCount, count);
    }

    [Fact]
    public void BuildsArguments()
    {
        var provider = new CodeHistorySearchProvider(TestData.CodeHistoryQuery("foo", "Jan", "*.cs;*.xaml", TestData.RemoteBranch, isRegex: true));

        Assert.Equal(
            ["log", "-Gfoo", "--regexp-ignore-case", "--author=Jan", "--pretty=format:%x1e%h%x09%H%x09%P%x09%an%x09%ad%x09%s", "--date=iso", "--name-status",
                "--end-of-options", "origin/main", "--", "*.cs", "*.xaml"],
            provider.GetArguments());
    }

    [Fact]
    public void BuildsCountArgumentsForFixedString()
    {
        var provider = new CodeHistorySearchProvider(TestData.CodeHistoryQuery("foo", isCaseSensitive: true));

        Assert.Equal(["log", "-Sfoo", "--pretty=format:", "--name-only", "--", "*"], provider.GetCountArguments());
    }
}
