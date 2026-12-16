using GitCodeSearch.Utilities;

namespace GitCodeSearch.Tests;

public class FuzzyMatcherTests
{
    [Theory]
    [InlineData("", "Toggle preview")]
    [InlineData("tgp", "Toggle preview")]
    [InlineData("TOGGLE", "Toggle preview")]
    [InlineData("save res", "Results: Save results")]
    [InlineData("xbc", "xbc b")]
    public void MatchesLettersInOrder(string query, string text)
    {
        Assert.NotNull(FuzzyMatcher.Score(query, text));
    }

    [Theory]
    [InlineData("pt", "Toggle preview")]
    [InlineData("zz", "Toggle preview")]
    [InlineData("previews", "Toggle preview")]
    public void RejectsMissingOrReorderedLetters(string query, string text)
    {
        Assert.Null(FuzzyMatcher.Score(query, text));
    }

    [Fact]
    public void PrefersWordStarts()
    {
        Assert.True(FuzzyMatcher.Score("sr", "Save results") > FuzzyMatcher.Score("sr", "Search for errors"));
    }

    [Fact]
    public void PrefersSubstringsAndPrefixes()
    {
        Assert.True(FuzzyMatcher.Score("fetch", "Fetch all") > FuzzyMatcher.Score("fetch", "Repositories: Fetch all"));
        Assert.True(FuzzyMatcher.Score("fetch", "Repositories: Fetch all") > FuzzyMatcher.Score("fetch", "Find every tab chooser"));
    }

    [Fact]
    public void TreatsCamelCaseHumpsAsWordStarts()
    {
        Assert.True(FuzzyMatcher.Score("gcs", "GitCodeSearch") > FuzzyMatcher.Score("gcs", "Agencies"));
    }
}
