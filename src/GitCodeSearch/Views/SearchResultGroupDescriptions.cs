using GitCodeSearch.Search.Result;
using System.ComponentModel;
using System.Globalization;

namespace GitCodeSearch.Views;

public class RepositoryGroupDescription : GroupDescription
{
    public override object? GroupNameFromItem(object item, int level, CultureInfo culture) => item switch
    {
        FileContentSearchResult result => result.Query.Repository,
        CommitMessageSearchResult result => result.Query.Repository,
        InactiveRepositorySearchResult result => result.Repository,
        MissingBranchRepositorySearchResult result => result.Query.Repository,
        BinaryFileSearchResult result => result.Query.Repository,
        ErrorSearchResult result => result.Query.Repository,
        _ => null
    };
}

/// <summary>
/// Results without a file (commits, errors) get an empty group name, which the view renders without a header.
/// </summary>
public class FileGroupDescription : GroupDescription
{
    public override object GroupNameFromItem(object item, int level, CultureInfo culture) => item switch
    {
        FileContentSearchResult result => result.Path,
        CodeHistorySearchResult result => result.Path,
        BinaryFileSearchResult result => result.Path,
        _ => string.Empty
    };
}
