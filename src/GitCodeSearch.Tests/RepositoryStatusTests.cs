using GitCodeSearch.Model;
using System;

namespace GitCodeSearch.Tests;

public class RepositoryStatusTests
{
    [Fact]
    public void ParsesBranchUpstreamAndChanges()
    {
        var lastFetch = new DateTime(2026, 11, 16, 12, 0, 0);
        string[] lines =
        [
            "# branch.oid 0123456789abcdef",
            "# branch.head main",
            "# branch.upstream origin/main",
            "# branch.ab +2 -3",
            "1 .M N... 100644 100644 100644 aaa bbb src/a.cs",
            "2 R. N... 100644 100644 100644 aaa bbb R100 src/new.cs\tsrc/old.cs",
            "u UU N... 100644 100644 100644 100644 aaa bbb ccc src/c.cs",
            "? new.txt",
        ];

        var status = RepositoryStatus.Parse(lines, lastFetch);

        Assert.Equal(new RepositoryStatus("main", "origin/main", 2, 3, 3, 1, lastFetch), status);
        Assert.Equal("↓3 ↑2 ●4", status!.Badge);
    }

    [Fact]
    public void BranchWithoutUpstream()
    {
        var status = RepositoryStatus.Parse(["# branch.head feature"], null);

        Assert.NotNull(status);
        Assert.Null(status.Upstream);
        Assert.False(status.HasChanges);
        Assert.Equal(string.Empty, status.Badge);
    }

    [Fact]
    public void ReturnsNullWithoutBranch()
    {
        Assert.Null(RepositoryStatus.Parse(["? new.txt"], null));
    }
}
