using GitCodeSearch.Model;

namespace GitCodeSearch.Search
{
    internal abstract record SearchQuery(Branch Branch, Repository Repository, bool IsCaseSensitive, bool IsRegex) 
        : RepositoryBranch(Repository, Branch);

    internal record FileContentSearchQuery(string Expression, string Pattern, Branch Branch, Repository Repository, bool IsCaseSensitive, bool IsRegex, bool IsWholeWord = false)
        : SearchQuery(Branch, Repository, IsCaseSensitive, IsRegex);

    internal record CommitMessageSearchQuery(string Expression, string Author, Branch Branch, Repository Repository, bool IsCaseSensitive, bool IsRegex)
        : SearchQuery(Branch, Repository, IsCaseSensitive, IsRegex);

    internal record CodeHistorySearchQuery(string Expression, string Author, string Pattern, Branch Branch, Repository Repository, bool IsCaseSensitive, bool IsRegex)
        : CommitMessageSearchQuery(Expression, Author, Branch, Repository, IsCaseSensitive, IsRegex);

}
