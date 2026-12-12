using GitCodeSearch.Search.Result;
using System;

namespace GitCodeSearch.Tests;

public class RemotePathTests
{
    private const string GitHubUrl = "https://github.com/org/repo";
    private const string GitLabUrl = "https://host/gitlab/org/repo";

    private static CodeHistorySearchResult HistoryResult(FileChangeType changeType, string parentHash = "parent1") =>
        new("Fix", "abc1234", "abc1234ffff", parentHash, "Jan", DateTime.Now, changeType, "src/a.cs", "src/a.cs", TestData.CodeHistoryQuery());

    [Fact]
    public void FileContentUsesBranchNameWithoutRemote()
    {
        var result = new FileContentSearchResult("foo", "src/a.cs", 1, 1, 3, TestData.FileContentQuery());

        Assert.Equal($"{GitHubUrl}/blob/main/src/a.cs", result.GetFileRemotePath(GitHubUrl, TestData.RemoteBranch));
    }

    [Theory]
    [InlineData(GitHubUrl, GitHubUrl + "/commit/abc1234")]
    [InlineData(GitLabUrl, GitLabUrl + "/-/commit/abc1234")]
    public void CommitPath(string repositoryUrl, string expected)
    {
        var result = new CommitMessageSearchResult("Fix", "abc1234", "abc1234ffff", "Jan", DateTime.Now, TestData.CommitMessageQuery());

        Assert.Equal(expected, result.GetCommitRemotePath(repositoryUrl));
    }

    [Theory]
    [InlineData(GitHubUrl, GitHubUrl + "/blob/abc1234ffff/src/a.cs")]
    [InlineData(GitLabUrl, GitLabUrl + "/-/blob/abc1234ffff/src/a.cs")]
    public void HistoryFileAtCommit(string repositoryUrl, string expected)
    {
        Assert.Equal(expected, HistoryResult(FileChangeType.Modified).GetFileRemotePath(repositoryUrl));
    }

    [Fact]
    public void DeletedFileIsShownFromParent()
    {
        Assert.Equal($"{GitHubUrl}/blob/parent1/src/a.cs", HistoryResult(FileChangeType.Deleted).GetFileRemotePath(GitHubUrl));
    }

    [Fact]
    public void DeletedFileWithoutParentUsesCommit()
    {
        Assert.Equal($"{GitHubUrl}/blob/abc1234ffff/src/a.cs", HistoryResult(FileChangeType.Deleted, parentHash: "").GetFileRemotePath(GitHubUrl));
    }
}
