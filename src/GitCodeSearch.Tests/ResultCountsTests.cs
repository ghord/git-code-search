using GitCodeSearch.Model;
using GitCodeSearch.Search.Result;
using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace GitCodeSearch.Tests;

public class ResultCountsTests
{
    private static readonly Repository OtherRepository = new(@"C:\other", true);

    private static (ObservableCollection<ISearchResult> Results, ResultCounts Counts) Create()
    {
        var results = new ObservableCollection<ISearchResult>();
        var counts = new ResultCounts();
        results.CollectionChanged += (_, e) => counts.Apply(e, results);
        return (results, counts);
    }

    private static FileContentSearchResult Line(string path, int line, Repository? repository = null) =>
        new("foo", path, line, 1, 3, TestData.FileContentQuery() with { Repository = repository ?? TestData.Repository });

    private static CommitMessageSearchResult Commit(string hash) =>
        new("fix", hash, hash, "Jan", DateTime.Now, TestData.CommitMessageQuery());

    private static CodeHistorySearchResult Change(string path) =>
        new("fix", "abc", "abc", "", "Jan", DateTime.Now, FileChangeType.Modified, path, path, TestData.CodeHistoryQuery());

    /// <summary>
    /// What the summary counted before, by looking at every result.
    /// </summary>
    private static (int Hits, int Files, int Repositories) CountAll(ObservableCollection<ISearchResult> results)
    {
        var hits = results.Where(ResultCounts.IsHit).ToList();
        int files = hits.Select(r => r switch
        {
            FileContentSearchResult file => (file.Query.Repository.Path, file.Path),
            CodeHistorySearchResult history => (history.Query.Repository.Path, history.Path),
            _ => default
        }).Where(f => f != default).Distinct().Count();
        int repositories = hits.Select(r => r switch
        {
            FileContentSearchResult file => file.Query.Repository.Path,
            CommitMessageSearchResult commit => commit.Query.Repository.Path,
            _ => string.Empty
        }).Distinct().Count();
        return (hits.Count, files, repositories);
    }

    [Fact]
    public void CountsHitsFilesAndRepositories()
    {
        var (results, counts) = Create();

        results.Add(Line("a.cs", 1));
        results.Add(Line("a.cs", 2));
        results.Add(Line("b.cs", 1));
        results.Add(Line("a.cs", 1, OtherRepository));
        results.Add(new ErrorSearchResult(TestData.FileContentQuery(), "fatal"));

        Assert.Equal(4, counts.Hits);
        Assert.Equal(3, counts.Files);
        Assert.Equal(2, counts.Repositories);
    }

    [Fact]
    public void CommitsAreInNoFile()
    {
        var (results, counts) = Create();

        results.Add(Commit("abc"));
        results.Add(Change("a.cs"));

        Assert.Equal(2, counts.Hits);
        Assert.Equal(1, counts.Files);
        Assert.Equal(1, counts.Repositories);
    }

    [Fact]
    public void FollowsEveryKindOfChangeLikeCountingAllResults()
    {
        // the changes of a search: adding, replacing the placeholder of an inactive repository, inserting, removing, clearing
        var (results, counts) = Create();
        var random = new Random(42);
        ISearchResult[] samples =
        [
            Line("a.cs", 1), Line("a.cs", 2), Line("b.cs", 1), Line("a.cs", 1, OtherRepository),
            Commit("abc"), Change("c.cs"), new InactiveRepositorySearchResult(OtherRepository, 3),
            new ErrorSearchResult(TestData.FileContentQuery(), "fatal"),
        ];

        for (int step = 0; step < 2_000; step++)
        {
            var sample = samples[random.Next(samples.Length)];
            int index = results.Count == 0 ? 0 : random.Next(results.Count);

            switch (random.Next(10))
            {
                case < 4: results.Add(sample); break;
                case < 6: results.Insert(index, sample); break;
                case 6 when results.Count > 0: results[index] = sample; break;
                case 7 when results.Count > 0: results.RemoveAt(index); break;
                case 8 when results.Count > 1: results.Move(index, 0); break;
                case 9 when step % 50 == 0: results.Clear(); break;
            }

            Assert.Equal(CountAll(results), (counts.Hits, counts.Files, counts.Repositories));
        }
    }
}
