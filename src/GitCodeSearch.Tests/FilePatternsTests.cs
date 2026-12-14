using GitCodeSearch.Search;
using GitCodeSearch.Search.Provider;
using System.Linq;

namespace GitCodeSearch.Tests;

public class FilePatternsTests
{
    [Theory]
    [InlineData("*.cs;*.xaml")]
    [InlineData("*.cs; *.xaml")]
    [InlineData(" *.cs ;  *.xaml ")]
    [InlineData("*.cs;;*.xaml;")]
    public void SpacesAndEmptyPatternsAreLeftOut(string pattern)
    {
        Assert.Equal(["*.cs", "*.xaml"], FilePatterns.Split(pattern));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(";")]
    [InlineData(null)]
    public void NoPatternGivesNoPathspec(string? pattern)
    {
        Assert.Empty(FilePatterns.Split(pattern));
    }

    [Fact]
    public void FileContentSearchWithoutPatternSearchesAllFiles()
    {
        var provider = new FileContentSearchProvider(TestData.FileContentQuery(pattern: ""));

        Assert.Equal("--", provider.GetArguments().Last());
    }

    [Fact]
    public void CodeHistorySearchTrimsPatterns()
    {
        var provider = new CodeHistorySearchProvider(TestData.CodeHistoryQuery(pattern: "*.cs; *.xaml;"));

        Assert.Equal(["--", "*.cs", "*.xaml"], provider.GetArguments().TakeLast(3));
    }
}
