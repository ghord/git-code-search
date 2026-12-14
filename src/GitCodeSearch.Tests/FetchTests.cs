using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Tests;

/// <summary>
/// Fetches with the real git from remotes in temporary directories.
/// </summary>
public sealed class FetchTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly TemporaryGitRepository origin_ = new();
    private readonly TemporaryGitRepository failing_ = new();
    private readonly TemporaryGitRepository working_ = new();

    public FetchTests()
    {
        origin_.Commit("a.txt", "a\n");
        failing_.RunGit("remote", "add", "origin", Path.Combine(origin_.RootDirectory, "missing"));
        working_.RunGit("remote", "add", "origin", origin_.Path);
    }

    public void Dispose()
    {
        origin_.Dispose();
        failing_.Dispose();
        working_.Dispose();
    }

    [Fact]
    public async Task FailedFetchIsKeptAndTheNextRepositoryIsFetched()
    {
        var repositories = new Repositories { failing_.Repository, working_.Repository };

        await repositories.FetchAllAsync(_ => { }, CancellationToken.None).WaitAsync(Timeout);

        Assert.NotNull(failing_.Repository.FetchError);
        Assert.Null(working_.Repository.FetchError);
    }

    [Fact]
    public async Task SuccessfulFetchClearsThePreviousError()
    {
        working_.Repository.FetchError = "an earlier failure";

        await new Repositories { working_.Repository }.FetchAllAsync(_ => { }, CancellationToken.None).WaitAsync(Timeout);

        Assert.Null(working_.Repository.FetchError);
    }

    [Fact]
    public async Task FetchTakingTooLongIsStoppedAndTheNextRepositoryIsFetched()
    {
        // ssh which waits as for a passphrase nobody types; the arguments git adds end in the comment
        failing_.RunGit("remote", "set-url", "origin", "ssh://example.invalid/repo.git");
        failing_.RunGit("config", "core.sshCommand", "sleep 20 #");
        var repositories = new Repositories { failing_.Repository, working_.Repository };

        var stopwatch = Stopwatch.StartNew();
        await repositories.FetchAllAsync(_ => { }, CancellationToken.None, interactive: false, TimeSpan.FromSeconds(1)).WaitAsync(Timeout);

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(15), $"took {stopwatch.Elapsed}");
        Assert.Contains("took longer than 1 s", failing_.Repository.FetchError);
        Assert.Null(working_.Repository.FetchError);
    }

    [Fact]
    public async Task CancelledFetchStopsWithoutAnError()
    {
        failing_.RunGit("remote", "set-url", "origin", "ssh://example.invalid/repo.git");
        failing_.RunGit("config", "core.sshCommand", "sleep 20 #");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new Repositories { failing_.Repository }.FetchAllAsync(_ => { }, cts.Token, interactive: false, TimeSpan.FromMinutes(5)).WaitAsync(Timeout));

        Assert.Null(failing_.Repository.FetchError);
    }

    [Fact]
    public async Task BackgroundFetchTellsGitNotToAsk()
    {
        var (output, _) = await GitProcess.RunWithErrorAsync(working_.Repository,
            ["-c", "alias.env=!echo $GIT_TERMINAL_PROMPT $GCM_INTERACTIVE $SSH_ASKPASS_REQUIRE", "env"],
            environment: Repository.NonInteractiveEnvironment).WaitAsync(Timeout);

        Assert.Equal("0 never never", output.Trim());
    }

    [Fact]
    public void FailedFetchesAreAWarningInTheStatusBar()
    {
        var failed = new Repository(@"C:\a", true) { FetchError = "fatal: could not read from remote repository" };
        var fine = new Repository(@"C:\b", true);

        var (summary, needsAttention) = RepositoryStatusViewModel.Summarize(new List<Repository> { failed, fine });

        Assert.True(needsAttention);
        Assert.Equal("⚠ Fetch failed in 1 repository", summary);
        Assert.Equal(("✓ Repositories up to date", false), RepositoryStatusViewModel.Summarize(new List<Repository> { fine }));
    }
}
