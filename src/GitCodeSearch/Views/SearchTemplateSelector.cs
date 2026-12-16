using GitCodeSearch.Search.Result;
using System.Windows;
using System.Windows.Controls;

namespace GitCodeSearch.Views;

internal class SearchTemplateSelector : DataTemplateSelector
{
    public DataTemplate? FileContentTemplate { get; set; }

    public DataTemplate? CommitMessageTemplate { get; set; }

    public DataTemplate? CodeHistoryTemplate { get; set; }

    public DataTemplate? InactiveRepositoryTemplate { get; set; }

    public DataTemplate? MissingBranchRepositoryTemplate { get; set; }

    public DataTemplate? BinaryFileTemplate { get; set; }

    public DataTemplate? ErrorTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container)
    {
        return item switch
        {
            FileContentSearchResult => FileContentTemplate,
            CodeHistorySearchResult => CodeHistoryTemplate,
            CommitMessageSearchResult => CommitMessageTemplate,
            InactiveRepositorySearchResult => InactiveRepositoryTemplate,
            MissingBranchRepositorySearchResult => MissingBranchRepositoryTemplate,
            BinaryFileSearchResult => BinaryFileTemplate,
            ErrorSearchResult => ErrorTemplate,
            _ => base.SelectTemplate(item, container)
        };
    }
}
