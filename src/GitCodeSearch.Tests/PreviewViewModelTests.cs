using GitCodeSearch.Search.Result;
using GitCodeSearch.ViewModels;

namespace GitCodeSearch.Tests;

public class PreviewViewModelTests
{
    private static PreviewViewModel CreatePreview(FileContentSearchResult result) => new(result, "content", [result], _ => { });

    [Fact]
    public void ResultOfTheSameSearchInTheSameFileSharesTheContent()
    {
        var query = TestData.FileContentQuery();
        var preview = CreatePreview(new FileContentSearchResult("foo", "src/a.cs", 1, 1, 3, query));

        Assert.True(preview.SharesContentWith(new FileContentSearchResult("foo", "src/a.cs", 7, 1, 3, query)));
        Assert.False(preview.SharesContentWith(new FileContentSearchResult("foo", "src/b.cs", 1, 1, 3, query)));
    }

    [Fact]
    public void ResultOfANewSearchReadsTheFileAgain()
    {
        // the same text searched again: the file may have changed since the first search
        var preview = CreatePreview(new FileContentSearchResult("foo", "src/a.cs", 1, 1, 3, TestData.FileContentQuery()));

        Assert.False(preview.SharesContentWith(new FileContentSearchResult("foo", "src/a.cs", 1, 1, 3, TestData.FileContentQuery())));
    }
}
