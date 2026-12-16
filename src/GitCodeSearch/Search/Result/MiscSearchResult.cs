using GitCodeSearch.Model;

namespace GitCodeSearch.Search.Result;

internal record InactiveRepositorySearchResult(Repository Repository, int Count) : ISearchResult
{
    public override string ToString() => $"{Count} result{(Count == 1 ? "" : "s")} (inactive)";
}

internal record MissingBranchRepositorySearchResult(SearchQuery Query) : ISearchResult
{
    public override string ToString() => $"Missing branch {Query.Branch} {(Query.Repository.Active ? "" : "(inactive)")}";
}

/// <summary>
/// git grep does not show the lines of a binary file, only that it matches.
/// </summary>
internal record BinaryFileSearchResult(string Path, FileContentSearchQuery Query) : ISearchResult
{
    public override string ToString() => $"Binary file {Path} matches";
}

internal record ErrorSearchResult(SearchQuery Query, string Error) : ISearchResult
{
    public override string ToString() => $"Error: {Error}";
}
