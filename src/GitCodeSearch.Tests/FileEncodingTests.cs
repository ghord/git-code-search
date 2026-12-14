using GitCodeSearch.Model;
using GitCodeSearch.Search;
using GitCodeSearch.Search.Provider;
using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Tests;

/// <summary>
/// Files in the ANSI code page (e.g. Windows-1250) next to UTF-8 ones, searched with the real git.
/// The text uses letters which the Western and the Central European code pages both have, so the tests pass in either.
/// </summary>
public sealed class FileEncodingTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// "foo" after two letters which are one byte in the code page, two in UTF-8: git reports the byte column 11 or 13.
    /// </summary>
    private const string Line = "Café über foo";

    private const string FileName = "zażółć.txt";

    private readonly TemporaryGitRepository temporary_ = new();

    public FileEncodingTests()
    {
        File.WriteAllBytes(Path.Combine(temporary_.Path, "ansi.txt"), TextDecoding.Fallback.GetBytes(Line + "\r\n"));
        File.WriteAllBytes(Path.Combine(temporary_.Path, "utf8.txt"), Encoding.UTF8.GetBytes(Line + "\n"));
        // a path is UTF-8 in git, whatever the encoding of the file
        File.WriteAllBytes(Path.Combine(temporary_.Path, FileName), TextDecoding.Fallback.GetBytes(Line + "\n"));
        temporary_.RunGit("add", "--all");
        temporary_.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--quiet", "-m", "Add files");
    }

    public void Dispose() => temporary_.Dispose();

    private async Task<Dictionary<string, FileContentSearchResult>> SearchAsync(Branch branch)
    {
        ISearchProvider provider = new FileContentSearchProvider(new FileContentSearchQuery("foo", "*", branch, temporary_.Repository, false, false));
        Dictionary<string, FileContentSearchResult> results = [];

        await foreach (var line in GitProcess.RunByteLinesAsync(temporary_.Repository, provider.GetArguments()).WithCancellation(CancellationToken.None))
        {
            Assert.True(provider.TryParseSearchResult(line, out var result));
            var fileResult = Assert.IsType<FileContentSearchResult>(result);
            results.Add(fileResult.Path, fileResult);
        }

        return results;
    }

    [Theory]
    [InlineData("")]
    [InlineData("HEAD")]
    public async Task LinesOfBothEncodingsAreDecodedAndTheMatchIsFound(string branch)
    {
        var results = await SearchAsync(branch.Length == 0 ? Branch.Empty : new Branch(branch)).WaitAsync(Timeout);

        Assert.Equal(["ansi.txt", "utf8.txt", FileName], results.Keys);

        foreach (var result in results.Values)
        {
            Assert.Equal(Line, result.Text);
            Assert.Equal(Line.IndexOf("foo") + 1, result.Column);
            Assert.Equal("foo", result.MatchText);
        }
    }

    [Fact]
    public async Task PreviewDecodesTheFileLikeItsResults()
    {
        var results = await SearchAsync(Branch.Empty).WaitAsync(Timeout);
        var inBranch = await SearchAsync(new Branch("HEAD")).WaitAsync(Timeout);

        Assert.Equal(Line + "\r\n", await results["ansi.txt"].GetFileContentAsync(CancellationToken.None));
        Assert.Equal(Line + "\r\n", await inBranch["ansi.txt"].GetFileContentAsync(CancellationToken.None));
        Assert.Equal(Line + "\n", await inBranch["utf8.txt"].GetFileContentAsync(CancellationToken.None));
    }

    [Fact]
    public async Task OutputLinesKeepTheirBytes()
    {
        List<byte[]> lines = [];
        await foreach (var line in GitProcess.RunByteLinesAsync(temporary_.Repository, ["show", "HEAD:ansi.txt"]))
            lines.Add(line);

        // the line end is removed, "\r\n" too
        Assert.Equal(TextDecoding.Fallback.GetBytes(Line), Assert.Single(lines));
    }
}

public class TextDecodingTests
{
    [Fact]
    public void Utf8StaysUtf8()
    {
        Assert.Equal("zażółć", TextDecoding.Decode(Encoding.UTF8.GetBytes("zażółć")));
    }

    [Fact]
    public void TextWhichIsNoUtf8IsInTheCodePageOfTheLanguage()
    {
        byte[] bytes = TextDecoding.Fallback.GetBytes("Café");

        Assert.Same(TextDecoding.Fallback, TextDecoding.Detect(bytes));
        Assert.Equal("Café", TextDecoding.Decode(bytes));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void FileWithAByteOrderMarkIsDecodedByIt(string encodingName)
    {
        var encoding = Encoding.GetEncoding(encodingName);
        byte[] bytes = [.. encoding.GetPreamble(), .. encoding.GetBytes("zażółć")];

        Assert.Equal("zażółć", TextDecoding.DecodeFile(bytes));
    }
}
