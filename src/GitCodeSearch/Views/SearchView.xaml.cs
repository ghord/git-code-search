using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System;

namespace GitCodeSearch.Views;

/// <summary>
/// Interaction logic for SearchView.xaml
/// </summary>
internal partial class SearchView : UserControl
{
    /// <summary>
    /// Group containers are virtualized and recreated on scroll, so the collapsed state has to be kept per group.
    /// </summary>
    private static readonly ConditionalWeakTable<CollectionViewGroup, StrongBox<bool>> collapsedGroups_ = [];

    /// <summary>
    /// Holding an arrow key moves the selection quickly, the preview loads only when it stops.
    /// </summary>
    private readonly DispatcherTimer previewTimer_ = new() { Interval = TimeSpan.FromMilliseconds(150) };

    public SearchView()
    {
        InitializeComponent();
        DataContextChanged += SearchView_DataContextChanged;
        previewTimer_.Tick += PreviewTimer_Tick;
    }

    private void ResultsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        previewTimer_.Stop();
        previewTimer_.Start();
    }

    private void PreviewTimer_Tick(object? sender, EventArgs e)
    {
        previewTimer_.Stop();
        if (DataContext is SearchViewModel viewModel)
            viewModel.UpdatePreview(ResultsListBox.SelectedItem as ISearchResult);
    }

    /// <summary>
    /// Shows the selected result when the hidden preview pane is opened.
    /// </summary>
    public void RefreshPreview() => PreviewTimer_Tick(null, EventArgs.Empty);

    /// <summary>
    /// The view is shared by the tabs, so only the selected tab may move the selection.
    /// </summary>
    private void SearchView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is SearchViewModel oldViewModel)
            oldViewModel.AdjacentResultRequested -= SelectAdjacentFileContentResult;
        if (e.NewValue is SearchViewModel newViewModel)
        {
            newViewModel.AdjacentResultRequested += SelectAdjacentFileContentResult;
            newViewModel.UpdateGrouping();
        }
    }

    /// <summary>
    /// Opens the menu of the button under it, as a drop-down; a right click opens it too.
    /// </summary>
    private void ExpandMenuButton_Click(object sender, RoutedEventArgs e)
    {
        if (ExpandMenuButton.ContextMenu is not { } menu)
            return;

        menu.PlacementTarget = ExpandMenuButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void ExpandAll_Click(object sender, RoutedEventArgs e) =>
        SetGroupsExpanded(_ => true);

    /// <summary>
    /// Keeps the repositories expanded, so the list shows the matching files.
    /// </summary>
    private void CollapseFiles_Click(object sender, RoutedEventArgs e) =>
        SetGroupsExpanded(group => group.Items.OfType<CollectionViewGroup>().Any());

    /// <summary>
    /// Group containers are virtualized, so the state is stored for every group and applied to the realized expanders.
    /// </summary>
    private void SetGroupsExpanded(Func<CollectionViewGroup, bool> isExpanded)
    {
        if (CollectionViewSource.GetDefaultView(ResultsListBox.ItemsSource)?.Groups is not { } groups)
            return;

        foreach (var group in AllGroups(groups))
            collapsedGroups_.AddOrUpdate(group, new StrongBox<bool>(!isExpanded(group)));

        foreach (var expander in FindVisualChildren<Expander>(ResultsListBox))
        {
            if (expander.DataContext is CollectionViewGroup group)
                expander.IsExpanded = isExpanded(group);
        }

        static IEnumerable<CollectionViewGroup> AllGroups(IEnumerable items)
        {
            foreach (var group in items.OfType<CollectionViewGroup>())
            {
                yield return group;
                foreach (var child in AllGroups(group.Items))
                    yield return child;
            }
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found)
                yield return found;
            foreach (var descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }

    private void SelectAdjacentFileContentResult(ISearchResult current, int direction) =>
        SelectAdjacentResult(direction, current, fileContentOnly: true, focus: false);

    private void GroupExpander_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Expander { DataContext: CollectionViewGroup group } expander && collapsedGroups_.TryGetValue(group, out var collapsed))
        {
            expander.IsExpanded = !collapsed.Value;
        }
    }

    /// <summary>
    /// Turns the chevron of a group to its new direction. The trigger of the template sets the direction at once, which
    /// is right where a group gets its state without the user: the virtualized list loads its groups as it scrolls.
    /// Only on a click the chevron turns, under a transform of its own, which is dropped when it has reached the trigger's angle.
    /// </summary>
    private void GroupExpanderToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle || toggle.Template.FindName("Chevron", toggle) is not UIElement chevron)
            return;

        double to = toggle.IsChecked == true ? 90 : 0;
        // a turn under way, when clicked again, goes on from where it is
        double from = chevron.ReadLocalValue(RenderTransformProperty) is RotateTransform turning ? turning.Angle : 90 - to;

        var rotation = new RotateTransform(from);
        chevron.RenderTransform = rotation;
        var animation = new DoubleAnimation(to, Motion.Normal) { EasingFunction = Motion.Ease };
        animation.Completed += (_, _) =>
        {
            if (chevron.RenderTransform == rotation)
                chevron.ClearValue(RenderTransformProperty);
        };
        rotation.BeginAnimation(RotateTransform.AngleProperty, animation);
    }

    private void GroupExpander_Toggled(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource != sender || sender is not Expander { DataContext: CollectionViewGroup group } expander)
            return;

        collapsedGroups_.AddOrUpdate(group, new StrongBox<bool>(!expander.IsExpanded));
    }

    /// <summary>
    /// Selects the next (direction 1) or previous (direction -1) result in display order, skipping collapsed groups.
    /// The move starts from <paramref name="current"/>, or from the selected result when it is not given.
    /// </summary>
    public void SelectAdjacentResult(int direction, object? current = null, bool fileContentOnly = false, bool focus = true)
    {
        current ??= ResultsListBox.SelectedItem;
        var items = GetDisplayedItems(CollectionViewSource.GetDefaultView(ResultsListBox.ItemsSource))
            .Where(item => !fileContentOnly || item is FileContentSearchResult || item == current)
            .ToList();
        if (items.Count == 0)
            return;

        int index = items.IndexOf(current);
        index = index < 0
            ? (direction > 0 ? 0 : items.Count - 1)
            : (index + direction + items.Count) % items.Count;

        var item = items[index];
        ResultsListBox.SelectedItem = item;
        ResultsListBox.ScrollIntoView(item);
        if (focus)
        {
            ResultsListBox.UpdateLayout();
            (ResultsListBox.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem)?.Focus();
        }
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
    /// The focused header and the results span the widest line, so bringing one into view as a whole would scroll horizontally.
    /// A header stays where it is; a result, e.g. the one Next in the preview selects, is brought into view only vertically:
    /// asked again for a thin strip at the left edge of what the list shows now, which keeps the horizontal position.
    /// </summary>
    private void GroupExpander_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
    {
        // the strip asked for below passes, through this group and the outer ones
        if (e.TargetObject is ListBoxItem && !e.TargetRect.IsEmpty)
            return;

        e.Handled = true;

        if (e.TargetObject is ListBoxItem item && item.ActualHeight > 0 && FindVisualChildren<ScrollViewer>(ResultsListBox).FirstOrDefault() is { } scrollViewer)
        {
            double left = scrollViewer.TranslatePoint(default, item).X;
            double x = Math.Clamp(left, 0, Math.Max(0, item.ActualWidth - 1));
            item.BringIntoView(new Rect(x, 0, 1, item.ActualHeight));
        }
    }
}
