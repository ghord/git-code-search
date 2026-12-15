using GitCodeSearch.Model;
using System;
using System.Diagnostics;
using System.IO;

namespace GitCodeSearch.Tests;

/// <summary>
/// A repository of the real git in a temporary directory, deleted on dispose.
/// </summary>
internal sealed class TemporaryGitRepository : IDisposable
{
    public TemporaryGitRepository()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(Path);
        Repository = new Repository(Path, true);
        RunGit("init", "--quiet");
    }

    /// <summary>
    /// Holds the repository and whatever a test creates next to it, e.g. a worktree.
    /// </summary>
    public string RootDirectory { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "GitCodeSearch.Tests", Guid.NewGuid().ToString("N"));

    public string Path => System.IO.Path.Combine(RootDirectory, "repository");

    public Repository Repository { get; }

    public void Commit(string fileName, string content)
    {
        File.WriteAllText(System.IO.Path.Combine(Path, fileName), content);
        RunGit("add", "--", fileName);
        CommitStaged($"Add {fileName}");
    }

    /// <summary>
    /// Commits what was added, e.g. files written as bytes in some encoding.
    /// </summary>
    public void CommitStaged(string message)
    {
        RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--quiet", "-m", message);
    }

    public void RunGit(params string[] arguments)
    {
        var psi = new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = Path,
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

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(RootDirectory, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);

            Directory.Delete(RootDirectory, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
