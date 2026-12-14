using GitCodeSearch.Model;

namespace GitCodeSearch.Tests;

public class RemoteRepositoryTests
{
    [Theory]
    [InlineData("https://github.com/org/repo.git", "https://github.com/org/repo")]
    [InlineData("https://github.com/org/repo", "https://github.com/org/repo")]
    [InlineData("https://github.com/org/repo/", "https://github.com/org/repo")]
    [InlineData("  https://github.com/org/repo.git\n", "https://github.com/org/repo")]
    [InlineData("http://server:8080/git/org/repo.git", "http://server:8080/git/org/repo")]
    [InlineData("https://aprisoscm.example.com/gitlab/group/repo.git", "https://aprisoscm.example.com/gitlab/group/repo")]
    public void HttpAddressIsTheWebPage(string remoteUrl, string expected)
    {
        Assert.Equal(expected, RemoteRepository.FromRemoteUrl(remoteUrl)?.WebUrl);
    }

    [Theory]
    [InlineData("https://user:secret-token@github.com/org/repo.git")]
    [InlineData("https://oauth2:glpat-xyz@github.com/org/repo.git")]
    [InlineData("https://user@github.com/org/repo.git")]
    public void UserNameAndPasswordAreLeftOut(string remoteUrl)
    {
        Assert.Equal("https://github.com/org/repo", RemoteRepository.FromRemoteUrl(remoteUrl)?.WebUrl);
    }

    [Theory]
    [InlineData("git@github.com:org/repo.git")]
    [InlineData("github.com:org/repo")]
    [InlineData("ssh://git@github.com/org/repo.git")]
    [InlineData("ssh://git@github.com:2222/org/repo.git")]
    [InlineData("git://github.com/org/repo.git")]
    public void SshAddressBecomesHttps(string remoteUrl)
    {
        Assert.Equal("https://github.com/org/repo", RemoteRepository.FromRemoteUrl(remoteUrl)?.WebUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(@"C:\repositories\repo")]
    [InlineData("C:/repositories/repo")]
    [InlineData(@"\\server\share\repo.git")]
    [InlineData("file:///C:/repositories/repo.git")]
    [InlineData("/home/user/repo.git")]
    [InlineData("../repo.git")]
    [InlineData("https://github.com/")]
    public void LocalOrMissingRemoteHasNoWebPage(string? remoteUrl)
    {
        Assert.Null(RemoteRepository.FromRemoteUrl(remoteUrl));
    }

    [Theory]
    [InlineData("https://host/gitlab/org/repo.git", true)]
    [InlineData("https://gitlab.com/org/repo.git", true)]
    [InlineData("git@gitlab.example.com:org/repo.git", true)]
    [InlineData("https://github.com/org/repo.git", false)]
    [InlineData("https://host/git/gitlabish/repo.git", false)]
    public void GitLabIsRecognized(string remoteUrl, bool isGitLab)
    {
        Assert.Equal(isGitLab, RemoteRepository.FromRemoteUrl(remoteUrl)!.IsGitLab);
    }

    [Fact]
    public void GitLabPagesHaveDash()
    {
        var remote = RemoteRepository.FromRemoteUrl("https://gitlab.com/org/repo.git")!;

        Assert.Equal("https://gitlab.com/org/repo/-/commit/abc1234", remote.GetCommitUrl("abc1234"));
        Assert.Equal("https://gitlab.com/org/repo/-/blob/main/src/a.cs#L5", remote.GetFileUrl("main", "src/a.cs", 5));
    }

    [Fact]
    public void FileWithoutLineHasNoAnchor()
    {
        var remote = RemoteRepository.FromRemoteUrl("https://github.com/org/repo")!;

        Assert.Equal("https://github.com/org/repo/blob/abc/src/a.cs", remote.GetFileUrl("abc", "src/a.cs"));
    }

    [Fact]
    public void NonAsciiPathIsEscaped()
    {
        var remote = RemoteRepository.FromRemoteUrl("https://github.com/org/repo")!;

        Assert.Equal("https://github.com/org/repo/blob/main/za%C5%BC%C3%B3%C5%82%C4%87.txt", remote.GetFileUrl("main", "zażółć.txt"));
    }
}
