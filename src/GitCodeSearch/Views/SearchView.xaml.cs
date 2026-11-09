using GitCodeSearch.Search.Result;
using GitCodeSearch.ViewModels;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace GitCodeSearch.Views
{
    /// <summary>
    /// Interaction logic for SearchView.xaml
    /// </summary>
    public partial class SearchView : UserControl
    {
        /// <summary>
        /// Group containers are virtualized and recreated on scroll, so the collapsed state has to be kept per group.
        /// </summary>
        private static readonly ConditionalWeakTable<CollectionViewGroup, StrongBox<bool>> collapsedGroups_ = new();

        public SearchView()
        {
            InitializeComponent();
        }

        private void GroupExpander_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is Expander { DataContext: CollectionViewGroup group } expander && collapsedGroups_.TryGetValue(group, out var collapsed))
            {
                expander.IsExpanded = !collapsed.Value;
            }
        }

        private void GroupExpander_Toggled(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource != sender || sender is not Expander { DataContext: CollectionViewGroup group } expander)
                return;

            collapsedGroups_.AddOrUpdate(group, new StrongBox<bool>(!expander.IsExpanded));
        }

        /// <summary>
        /// Selects the next (direction 1) or previous (direction -1) result in display order, skipping collapsed groups.
        /// </summary>
        public void SelectAdjacentResult(int direction)
        {
            var items = GetDisplayedItems(CollectionViewSource.GetDefaultView(ResultsListBox.ItemsSource)).ToList();
            if (items.Count == 0)
                return;

            int index = items.IndexOf(ResultsListBox.SelectedItem);
            index = index < 0
                ? (direction > 0 ? 0 : items.Count - 1)
                : (index + direction + items.Count) % items.Count;

            var item = items[index];
            ResultsListBox.SelectedItem = item;
            ResultsListBox.ScrollIntoView(item);
            ResultsListBox.UpdateLayout();
            (ResultsListBox.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem)?.Focus();

            if (DataContext is SearchViewModel viewModel && item is ISearchResult result)
                viewModel.UpdateOpenPreview(result);
        }

        private static IEnumerable<object> GetDisplayedItems(ICollectionView view)
        {
            return view.Groups == null ? view.Cast<object>() : Flatten(view.Groups);

            static IEnumerable<object> Flatten(IEnumerable items)
            {
                foreach (var item in items)
                {
                    if (item is not CollectionViewGroup group)
                        yield return item;
                    else if (!collapsedGroups_.TryGetValue(group, out var collapsed) || !collapsed.Value)
                        foreach (var child in Flatten(group.Items))
                            yield return child;
                }
            }
        }

        /// <summary>
        /// Code history results are grouped by file too, but the file menu commands accept only file content results.
        /// </summary>
        private void FileGroupHeader_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: not FileContentSearchResult })
                e.Handled = true;
        }

        private void ResultsListBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && ResultsListBox.SelectedItem is ISearchResult result && DataContext is SearchViewModel viewModel)
            {
                viewModel.OpenResult(result);
                e.Handled = true;
            }
        }

        /// <summary>
        /// The focused header spans the widest line, so bringing it into view would scroll horizontally.
        /// </summary>
        private void GroupExpander_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
        {
            //if (e.TargetObject is not ListBoxItem)
                e.Handled = true;
        }
    }
}
