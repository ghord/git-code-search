using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using GitCodeSearch.Views;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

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

        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        UpdatePreviewColumn();

        RestorePlacement();
        Closing += (s, e) => SavePlacement();
    }

    /// <summary>
    /// The saved bounds are used only when they are still on a screen, a monitor may have been disconnected.
    /// </summary>
    private void RestorePlacement()
    {
        if (Settings.Current.MainWindow is not { } placement || placement.Width < 300 || placement.Height < 200)
            return;

        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var bounds = new Rect(placement.Left, placement.Top, placement.Width, placement.Height);
        if (!screen.IntersectsWith(bounds) || Rect.Intersect(screen, bounds).Width < 100)
            return;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = placement.Left;
        Top = placement.Top;
        Width = placement.Width;
        Height = placement.Height;
        if (placement.IsMaximized)
            WindowState = WindowState.Maximized;
    }

    private void SavePlacement()
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        if (!bounds.IsEmpty)
            Settings.Current.MainWindow = new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized);

        if (ViewModel.IsPreviewVisible && PreviewColumn.ActualWidth > 0)
            Settings.Current.PreviewWidth = PreviewColumn.ActualWidth;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsPreviewVisible))
            return;

        UpdatePreviewColumn();

        if (ViewModel.IsPreviewVisible)
            FindVisualChild<SearchView>(TabControl)?.RefreshPreview();
    }

    /// <summary>
    /// A hidden pane must not keep its width, the results then take the whole window.
    /// </summary>
    private void UpdatePreviewColumn()
    {
        PreviewColumn.MinWidth = ViewModel.IsPreviewVisible ? 200 : 0;
        PreviewColumn.Width = ViewModel.IsPreviewVisible
            ? new GridLength(Math.Max(200, Settings.Current.PreviewWidth))
            : new GridLength(0);
    }

    private void PreviewSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        Settings.Current.PreviewWidth = PreviewColumn.ActualWidth;
    }

    /// <summary>
    /// The headers are in one scrolled row, so a new or selected tab may be out of view.
    /// </summary>
    private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // selection changes of the result lists bubble up too
        if (e.OriginalSource != TabControl)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (TabControl.ItemContainerGenerator.ContainerFromItem(TabControl.SelectedItem) is TabItem tabItem)
                tabItem.BringIntoView();
        });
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
