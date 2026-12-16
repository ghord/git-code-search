using GitCodeSearch.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GitCodeSearch.Views;

/// <summary>
/// Interaction logic for RepositoriesSettingsView.xaml
/// </summary>
internal partial class RepositoriesSettingsView : UserControl
{
    public RepositoriesSettingsView()
    {
        InitializeComponent();
    }

    private void RepositoriesDataGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && DataContext is SettingsViewModel viewModel
            && viewModel.RemoveRepositoriesCommand.CanExecute(RepositoriesDataGrid.SelectedItems))
        {
            viewModel.RemoveRepositoriesCommand.Execute(RepositoriesDataGrid.SelectedItems);
            e.Handled = true;
        }
    }

    /// <summary>
    /// A double click activates or deactivates the repository; on the check box itself its own clicks do that.
    /// </summary>
    private void RepositoriesDataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (FindRow(e.OriginalSource as DependencyObject) is { DataContext: RepositoryViewModel repository })
        {
            repository.Active = !repository.Active;
            e.Handled = true;
        }
    }

    /// <summary>
    /// The row under the mouse; null for the headers and for the check box, which toggles on its own clicks.
    /// </summary>
    private static DataGridRow? FindRow(DependencyObject? element)
    {
        for (; element != null; element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
        {
            if (element is ToggleButton)
                return null;
            if (element is DataGridRow row)
                return row;
        }
        return null;
    }
}
