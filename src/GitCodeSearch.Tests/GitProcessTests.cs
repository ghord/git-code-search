using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Tests;

/// <summary>
/// Runs the real git in a temporary repository.
/// </summary>
public sealed class GitProcessTests : IDisposable
{
    private static readonly TimeSpan Timeout = TestData.GitTimeout;

    /// <summary>
    /// Far more than the pipe buffer of a few kB, which git fills and then waits for when nobody reads the output.
    /// </summary>
    private const int LargeLineCount = 20_000;

    private readonly TemporaryGitRepository temporary_ = new();
    private readonly Repository repository_;

    public GitProcessTests()
    {
        repository_ = temporary_.Repository;
        temporary_.Commit("large.txt", string.Join("\n", Enumerable.Range(0, LargeLineCount).Select(i => $"line {i}")) + "\n");
    }

    public void Dispose() => temporary_.Dispose();

    [Fact]
    public async Task RunVoidAsyncEndsWhenGitWritesMuchOutput()
    {
        string error = await GitProcess.RunVoidAsync(repository_, ["show", "HEAD:large.txt"]).WaitAsync(Timeout);

        Assert.Empty(error);
    }

    [Fact]
    public async Task RunAsyncReturnsTheWholeOutput()
    {
        string output = await GitProcess.RunAsync(repository_, ["show", "HEAD:large.txt"]).WaitAsync(Timeout);

        Assert.Equal(LargeLineCount, output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task RunVoidAsyncReturnsTheErrorOfFailedGit()
    {
        string error = await GitProcess.RunVoidAsync(repository_, ["show", "HEAD:missing.txt"]).WaitAsync(Timeout);

        Assert.Contains("missing.txt", error);
    }

    [Fact]
    public async Task RunLinesAsyncReturnsAllLines()
    {
        var lines = await CollectAsync(GitProcess.RunLinesAsync(repository_, ["show", "HEAD:large.txt"])).WaitAsync(Timeout);

        Assert.Equal(LargeLineCount, lines.Count);
        Assert.Equal("line 0", lines[0]);
    }

    [Fact]
    public async Task RunLinesAsyncGivesTheErrorSeparately()
    {
        string? error = null;

        var lines = await CollectAsync(GitProcess.RunLinesAsync(repository_, ["show", "HEAD:missing.txt"], onError: e => error = e)).WaitAsync(Timeout);

        Assert.Empty(lines);
        Assert.NotNull(error);
        Assert.Contains("missing.txt", error);
    }

    [Fact]
    public async Task RunLinesAsyncGivesNoErrorWhenGitSucceeds()
    {
        string? error = null;

        await CollectAsync(GitProcess.RunLinesAsync(repository_, ["show", "HEAD:large.txt"], onError: e => error = e)).WaitAsync(Timeout);

        Assert.Null(error);
    }

    [Fact]
    public async Task RunLinesAsyncCanStopEarly()
    {
        static async Task<string?> FirstAsync(IAsyncEnumerable<string> lines)
        {
            await foreach (var line in lines)
                return line;
            return null;
        }

        string? first = await FirstAsync(GitProcess.RunLinesAsync(repository_, ["show", "HEAD:large.txt"])).WaitAsync(Timeout);

        Assert.Equal("line 0", first);
    }

    [Fact]
    public async Task RunLinesAsyncStopsWhenCancelled()
    {
        using var cts = new CancellationTokenSource();
        int count = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var line in GitProcess.RunLinesAsync(repository_, ["show", "HEAD:large.txt"], cancellationToken: cts.Token))
            {
                if (++count == 10)
                    cts.Cancel();
            }

            // the enumeration may also end quietly at a line boundary
            cts.Token.ThrowIfCancellationRequested();
        }).WaitAsync(Timeout);

        Assert.True(count < LargeLineCount);
    }

    /// <summary>
    /// git which prints nothing for a long time, like git log -S or a rare text in a large repository;
    /// the shell and sleep it starts keep the output of git open even when git itself is killed.
    /// </summary>
    private static readonly string[] SilentGit = ["-c", "alias.silent=!sleep 20; echo done", "silent"];

    /// <summary>
    /// A new search cancels the running one, which has to end at once instead of when git ends.
    /// </summary>
    private static readonly TimeSpan CancelledEnd = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task RunLinesAsyncEndsAtOnceWhenCancelledWhileGitIsSilent()
    {
        using var cts = new CancellationTokenSource();
        var lines = CollectAsync(GitProcess.RunLinesAsync(repository_, SilentGit, cancellationToken: cts.Token));

        await Task.Delay(500);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lines.WaitAsync(CancelledEnd));
    }

    [Fact]
    public async Task RunWithErrorAsyncEndsAtOnceWhenCancelledWhileGitIsSilent()
    {
        using var cts = new CancellationTokenSource();
        var run = GitProcess.RunWithErrorAsync(repository_, SilentGit, cancellationToken: cts.Token);

        await Task.Delay(500);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(CancelledEnd));
    }

    [Fact]
    public async Task BranchesOfAFailingRepositoryAreEmpty()
    {
        string notRepository = Path.Combine(temporary_.RootDirectory, "not-a-repository");
        Directory.CreateDirectory(notRepository);

        // git looks for a repository in the parent directories, the ceiling stops it at the temporary one
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", temporary_.RootDirectory);
        try
        {
            var branches = await CollectAsync(new Repository(notRepository, true).GetBranchesAsync()).WaitAsync(Timeout);

            Assert.Empty(branches);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", null);
        }
    }

    [Fact]
    public async Task PathsWithNonAsciiCharactersAreNotQuoted()
    {
        temporary_.Commit("zażółć.txt", "foo\n");

        var files = await CollectAsync(GitProcess.RunLinesAsync(repository_, ["ls-files"])).WaitAsync(Timeout);

        Assert.Contains("zażółć.txt", files);
    }

    internal static async Task<List<string>> CollectAsync(IAsyncEnumerable<string> lines)
    {
        List<string> result = [];
        await foreach (var line in lines)
            result.Add(line);
        return result;
    }
}
