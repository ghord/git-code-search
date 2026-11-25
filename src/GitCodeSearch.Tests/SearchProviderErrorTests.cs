using GitCodeSearch.Model;
using GitCodeSearch.Search.Provider;
using GitCodeSearch.Search.Result;
using System;

namespace GitCodeSearch.Tests;

[CollectionDefinition(nameof(SettingsCollection), DisableParallelization = true)]
public class SettingsCollection;

/// <summary>
/// Changes the static <see cref="Settings.Current"/>, so it must not run in parallel with other tests.
/// </summary>
[Collection(nameof(SettingsCollection))]
public sealed class SearchProviderErrorTests : IDisposable
{
    private readonly Settings originalSettings_ = Settings.Current;

    public void Dispose() => Settings.Current = originalSettings_;

    private static FileContentSearchProvider CreateProvider(bool warnOnMissingBranch)
    {
        Settings.Current = new Settings { WarnOnMissingBranch = warnOnMissingBranch };
        return new FileContentSearchProvider(TestData.FileContentQuery(branch: TestData.RemoteBranch));
    }

    [Theory]
    [InlineData("fatal: unable to resolve revision: origin/main")]
    [InlineData("fatal: ambiguous argument 'origin/main': unknown revision")]
    [InlineData("fatal: bad revision 'origin/main'")]
    public void ReportsMissingBranchWhenWarningIsEnabled(string error)
    {
        var provider = CreateProvider(warnOnMissingBranch: true);

        Assert.True(provider.TryParseErrorResult(error, out var errorResult));
        Assert.IsType<MissingBranchRepositorySearchResult>(errorResult);
    }

    [Fact]
    public void HidesMissingBranchWhenWarningIsDisabled()
    {
        var provider = CreateProvider(warnOnMissingBranch: false);

        Assert.False(provider.TryParseErrorResult("fatal: bad revision 'origin/main'", out _));
    }

    [Fact]
    public void IgnoresEmptyError()
    {
        var provider = CreateProvider(warnOnMissingBranch: true);

        Assert.False(provider.TryParseErrorResult(string.Empty, out var errorResult));
        Assert.Null(errorResult);
    }

    [Fact]
    public void ReportsOtherErrorTrimmed()
    {
        var provider = CreateProvider(warnOnMissingBranch: true);

        Assert.True(provider.TryParseErrorResult("fatal: not a git repository\n", out var errorResult));
        Assert.Equal("fatal: not a git repository", Assert.IsType<ErrorSearchResult>(errorResult).Error);
    }
}
