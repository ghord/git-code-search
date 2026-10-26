using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using GitCodeSearch.Views;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GitCodeSearch;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private MainViewModel ViewModel
    {
        get => field;
        set
        {
            field = value;
            DataContext = value;
        }
    }

    public MainWindow()
    {
        InitializeComponent();
        ViewModel = new MainViewModel();
        Activated += (s, e) => ViewModel.RepositoryStatus.RefreshOnActivation();
        Closing += (s, e) => ViewModel.RepositoryStatus.CancelAutoFetch();

        ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
        Closed += (s, e) => ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
    }

    private void ThemeManager_ThemeChanged(object? sender, System.EventArgs e)
    {
        TabControl.ItemContainerStyle = ThemeManager.Rebase(TabControl.ItemContainerStyle);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;

        if (e.Key == Key.F && modifiers is (ModifierKeys.Control | ModifierKeys.Shift) or ModifierKeys.Control)
        {
            SearchBox.Focus();
            (SearchBox.Template.FindName("PART_EditableTextBox", SearchBox) as TextBox)?.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.F8 && modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            FindVisualChild<SearchView>(TabControl)?.SelectAdjacentResult(modifiers == ModifierKeys.Shift ? -1 : 1);
            e.Handled = true;
        }
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found)
                return found;
            if (FindVisualChild<T>(child) is T descendant)
                return descendant;
        }
        return null;
    }

    private void CloseButton_Click(object sender, MouseButtonEventArgs e)
    {
        CloseTabItem(sender);
    }

    private void TabItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            CloseTabItem(sender);
        }
    }

    private void CloseTabItem(object sender)
    {
        if (sender is FrameworkElement frameworkElement 
            && frameworkElement.DataContext is SearchViewModel searchResultsViewModel)
        {
            ViewModel.CloseTab(searchResultsViewModel);
        }
    }

    private void TabItem_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.Source is TabItem tabItem)
        {
            if (Mouse.PrimaryDevice.LeftButton == MouseButtonState.Pressed)
            {
                DragDrop.DoDragDrop(tabItem, tabItem, DragDropEffects.All);
            }
        }
    }

    private void TabItem_Drop(object sender, DragEventArgs e)
    {
        if (e.Source is TabItem targetTabItem &&
            e.Data.GetData(typeof(TabItem)) is TabItem sourceTabItem &&
            !targetTabItem.Equals(sourceTabItem))
        {
            var sourceSearchResults = (SearchViewModel)sourceTabItem.DataContext;
            var targetSearchResults = (SearchViewModel)targetTabItem.DataContext;

            ViewModel.SearchController.MoveTo(sourceSearchResults, targetSearchResults);
        }
    }
}
