using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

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

        private void DataGrid_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
        {
            e.Handled = true;
        }
    }
}
