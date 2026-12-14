using GitCodeSearch.Model;
using System;
using System.IO;

namespace GitCodeSearch.Tests;

public sealed class RepositoryTests : IDisposable
{
    private readonly TemporaryGitRepository temporary_ = new();

    public RepositoryTests()
    {
        temporary_.Commit("a.txt", "a\n");
    }

    public void Dispose() => temporary_.Dispose();

    private string MainGitDirectory => Path.Combine(temporary_.Path, ".git");

    [Fact]
    public void RepositoryIsActive()
    {
        Assert.True(temporary_.Repository.IsActiveRepository());
        Assert.Equal(MainGitDirectory, Repository.GetCommonGitDirectory(temporary_.Path));
    }

    [Fact]
    public void WorktreeIsActiveAndSharesTheGitDirectory()
    {
        string worktree = Path.Combine(temporary_.RootDirectory, "worktree");
        temporary_.RunGit("worktree", "add", "--quiet", worktree);

        Assert.True(File.Exists(Path.Combine(worktree, ".git")));
        Assert.True(new Repository(worktree, true).IsActiveRepository());
        Assert.Equal(Path.GetFullPath(MainGitDirectory), Path.GetFullPath(Repository.GetCommonGitDirectory(worktree)!));
    }

    [Fact]
    public void SubmoduleUsesItsOwnGitDirectory()
    {
        // a submodule has a .git file with a relative path and no commondir file
        string submodule = Path.Combine(temporary_.Path, "module");
        string moduleGitDirectory = Path.Combine(MainGitDirectory, "modules", "module");
        Directory.CreateDirectory(submodule);
        Directory.CreateDirectory(moduleGitDirectory);
        File.WriteAllText(Path.Combine(submodule, ".git"), "gitdir: ../.git/modules/module\n");

        Assert.True(Repository.IsGitRepository(submodule));
        Assert.Equal(Path.GetFullPath(moduleGitDirectory), Repository.GetCommonGitDirectory(submodule));
    }

    [Fact]
    public void DirectoryWithoutGitIsNotARepository()
    {
        string directory = Path.Combine(temporary_.RootDirectory, "plain");
        Directory.CreateDirectory(directory);

        Assert.False(Repository.IsGitRepository(directory));
        Assert.Null(Repository.GetCommonGitDirectory(directory));
        Assert.False(Repository.IsGitRepository(Path.Combine(temporary_.RootDirectory, "missing")));
        Assert.False(Repository.IsGitRepository(null));
    }

    [Fact]
    public void InvalidGitFileGivesNoGitDirectory()
    {
        string directory = Path.Combine(temporary_.RootDirectory, "broken");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, ".git"), "not a git file");

        Assert.Null(Repository.GetCommonGitDirectory(directory));
    }
}
