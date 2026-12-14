using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Far more than the pipe buffer of a few kB, which git fills and then waits for when nobody reads the output.
    /// </summary>
    private const int LargeLineCount = 20_000;

    private readonly string directory_ = Path.Combine(Path.GetTempPath(), "GitCodeSearch.Tests", Guid.NewGuid().ToString("N"));
    private readonly Repository repository_;

    public GitProcessTests()
    {
        Directory.CreateDirectory(directory_);
        repository_ = new Repository(directory_, true);

        RunGit("init", "--quiet");
        File.WriteAllLines(Path.Combine(directory_, "large.txt"), Enumerable.Range(0, LargeLineCount).Select(i => $"line {i}"));
        RunGit("add", "large.txt");
        RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--quiet", "-m", "Large file");
    }

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory_, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);

            Directory.Delete(directory_, true);
        }
        catch (IOException)
        {
        }
    }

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
            await foreach (var line in GitProcess.RunLinesAsync(repository_, ["show", "HEAD:large.txt"], cts.Token))
            {
                if (++count == 10)
                    cts.Cancel();
            }

            // the enumeration may also end quietly at a line boundary
            cts.Token.ThrowIfCancellationRequested();
        }).WaitAsync(Timeout);

        Assert.True(count < LargeLineCount);
    }

    [Fact]
    public async Task BranchesOfAFailingRepositoryAreEmpty()
    {
        string notRepository = Path.Combine(directory_, "not-a-repository");
        Directory.CreateDirectory(notRepository);

        // git looks for a repository in the parent directories, the ceiling stops it at the temporary one
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", directory_);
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

    private static async Task<List<string>> CollectAsync(IAsyncEnumerable<string> lines)
    {
        List<string> result = [];
        await foreach (var line in lines)
            result.Add(line);
        return result;
    }

    private void RunGit(params string[] arguments)
    {
        var psi = new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = directory_,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi)!;
        var output = process.StandardOutput.ReadToEndAsync();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {error} {output.Result}");
    }
}
