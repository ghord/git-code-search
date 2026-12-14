using GitCodeSearch.Search.Provider;
using GitCodeSearch.Search.Result;
using System.Linq;

namespace GitCodeSearch.Tests;

public class FileContentSearchProviderTests
{
    private static FileContentSearchResult Parse(FileContentSearchProvider provider, string line)
    {
        Assert.True(provider.TryParseSearchResult(line, out var result));
        return Assert.IsType<FileContentSearchResult>(result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PassesWholeWordToGrep(bool isWholeWord)
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery(isWholeWord: isWholeWord));

        Assert.Equal(isWholeWord, provider.GetArguments().Contains("--word-regexp"));
        Assert.Equal(isWholeWord, provider.GetCountArguments().Contains("--word-regexp"));
    }

    [Fact]
    public void SplitsTrimmedTextAroundMatch()
    {
        var result = Parse(new FileContentSearchProvider(TestData.FileContentQuery()), "a.cs:1:9:    var foo = 1;");

        Assert.Equal("var ", result.TextBeforeMatch);
        Assert.Equal("foo", result.MatchText);
        Assert.Equal(" = 1;", result.TextAfterMatch);
    }

    [Fact]
    public void ParsesLocalLine()
    {
        var result = Parse(new FileContentSearchProvider(TestData.FileContentQuery()), "src/a.cs:12:9:    var x = foo;");

        Assert.Equal("src/a.cs", result.Path);
        Assert.Equal(12, result.Line);
        Assert.Equal(9, result.Column);
        Assert.Equal(3, result.Length);
        Assert.Equal("var x = foo;", result.Text);
        Assert.Equal("a.cs", result.ShortPath);
    }

    [Fact]
    public void ParsesLineWithBranchPrefix()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery(branch: TestData.RemoteBranch));

        var result = Parse(provider, "origin/main:src/a.cs:3:1:foo");

        Assert.Equal("src/a.cs", result.Path);
        Assert.Equal(3, result.Line);
    }

    [Fact]
    public void RejectsLineOfAnotherBranch()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery(branch: TestData.RemoteBranch));

        Assert.False(provider.TryParseSearchResult("origin/develop:src/a.cs:3:1:foo", out _));
    }

    [Fact]
    public void ParsesBinaryFileAsBinaryResult()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery());

        Assert.True(provider.TryParseSearchResult("Binary file docs/my image.png matches", out var result));
        Assert.Equal("docs/my image.png", Assert.IsType<BinaryFileSearchResult>(result).Path);
    }

    [Fact]
    public void ParsesBinaryFileWithBranchPrefix()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery(branch: TestData.RemoteBranch));

        Assert.True(provider.TryParseSearchResult("Binary file origin/main:lib/a.dll matches", out var result));
        Assert.Equal("lib/a.dll", Assert.IsType<BinaryFileSearchResult>(result).Path);
        Assert.False(provider.TryParseSearchResult("Binary file origin/develop:lib/a.dll matches", out _));
    }

    [Fact]
    public void BinaryFileIsNotAnError()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery());

        provider.TryParseSearchResult("Binary file a.png matches", out var result);

        Assert.IsNotType<ErrorSearchResult>(result);
    }

    [Fact]
    public void KeepsColonsInLineText()
    {
        var result = Parse(new FileContentSearchProvider(TestData.FileContentQuery()), "a.cs:1:1:foo: bar: baz");

        Assert.Equal("foo: bar: baz", result.Text);
    }

    [Fact]
    public void ConvertsByteColumnToCharColumn()
    {
        // "zażółć " takes 11 bytes in UTF-8 but 7 characters
        var result = Parse(new FileContentSearchProvider(TestData.FileContentQuery()), "a.txt:1:12:zażółć foo");

        Assert.Equal(8, result.Column);
    }

    [Fact]
    public void ComputesMatchLengthFromRegex()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery("fo+", isRegex: true));

        var result = Parse(provider, "a.cs:1:3:  foooo bar");

        Assert.Equal(5, result.Length);
    }

    [Fact]
    public void UsesExpressionLengthForInvalidRegex()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery("(foo", isRegex: true));

        var result = Parse(provider, "a.cs:1:1:(foo");

        Assert.Equal(4, result.Length);
    }

    [Theory]
    [InlineData("a.cs:1:1")]
    [InlineData("a.cs:x:1:foo")]
    [InlineData("a.cs:1:x:foo")]
    [InlineData("")]
    public void RejectsInvalidLine(string line)
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery());

        Assert.False(provider.TryParseSearchResult(line, out _));
    }

    [Theory]
    [InlineData("src/a.cs:3", true, 3)]
    [InlineData("origin/main:src/a.cs:7", true, 7)]
    [InlineData("src/a.cs", false, 0)]
    [InlineData("src/a.cs:x", false, 0)]
    public void ParsesCount(string line, bool expected, int expectedCount)
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery());

        Assert.Equal(expected, provider.TryParseCount(line, out int count));
        Assert.Equal(expectedCount, count);
    }

    [Fact]
    public void BuildsArgumentsForLocalFixedStringSearch()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery("foo", "*.cs;*.xaml"));

        Assert.Equal(
            ["grep", "--fixed-strings", "--no-color", "--line-number", "--column", "--ignore-case", "-e", "foo", "--", "*.cs", "*.xaml"],
            provider.GetArguments());
    }

    [Fact]
    public void BuildsArgumentsForCaseSensitiveRegexSearchInBranch()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery("fo+", branch: TestData.RemoteBranch, isCaseSensitive: true, isRegex: true));

        Assert.Equal(
            ["grep", "--perl-regexp", "--no-color", "--line-number", "--column", "-e", "fo+", "--end-of-options", "origin/main", "--", "*"],
            provider.GetArguments());
    }

    [Fact]
    public void BuildsCountArguments()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery(isCaseSensitive: true));

        Assert.Equal(["grep", "--fixed-strings", "--no-color", "--count", "-I", "-e", "foo", "--", "*"], provider.GetCountArguments());
    }
}
