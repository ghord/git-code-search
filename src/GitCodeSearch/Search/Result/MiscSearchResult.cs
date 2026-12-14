using GitCodeSearch.Model;

namespace GitCodeSearch.Search.Result;

public record InactiveRepositorySearchResult(Repository Repository, int Count) : ISearchResult
{
    public override string ToString() => $"{Count} result{(Count == 1 ? "" : "s")} (inactive)";
}

public record MissingBranchRepositorySearchResult(SearchQuery Query) : ISearchResult
{
    public override string ToString() => $"Missing branch {Query.Branch} {(Query.Repository.Active ? "" : "(inactive)")}";
}

/// <summary>
/// git grep does not show the lines of a binary file, only that it matches.
/// </summary>
public record BinaryFileSearchResult(string Path, FileContentSearchQuery Query) : ISearchResult
{
    public override string ToString() => $"Binary file {Path} matches";
}

public record ErrorSearchResult(SearchQuery Query, string Error) : ISearchResult
{
    public override string ToString() => $"Error: {Error}";
}
