using GitCodeSearch.Model;
using GitCodeSearch.ViewModels;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace GitCodeSearch.Tests;

/// <summary>
/// The tabs read the static <see cref="Settings.Current"/>, which these tests replace.
/// </summary>
[Collection(nameof(SettingsCollection))]
public sealed class SearchControllerTests : IDisposable
{
    private readonly Settings originalSettings_ = Settings.Current;

    public SearchControllerTests() => Settings.Current = new Settings { UseTabs = true };

    public void Dispose() => Settings.Current = originalSettings_;

    private sealed class PreviewHost : IPreviewHost
    {
        public PreviewViewModel? FilePreview => null;
        public bool IsPreviewVisible => false;
        public void ShowPreview(ViewModelBase? preview, bool reveal) { }
    }

    private static SearchController CreateController(int tabs)
    {
        var controller = new SearchController(_ => { }, new PreviewHost());

        for (int i = 0; i < tabs; i++)
            controller.Add(new SearchViewModel($"search {i}", string.Empty, _ => { }, new PreviewHost()));

        return controller;
    }

    private static List<string?> RecordPropertyChanges(SearchController controller)
    {
        List<string?> changes = [];
        ((INotifyPropertyChanged)controller).PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        return changes;
    }

    [Fact]
    public void CurrentIsNullWithoutTabs()
    {
        var controller = CreateController(0);

        Assert.Equal(-1, controller.CurrentIndex);
        Assert.Null(controller.Current);
    }

    [Fact]
    public void ChangingTheIndexReportsTheCurrentTab()
    {
        // bound as the parameter of Ctrl+W, which closes the current tab
        var controller = CreateController(2);
        var changes = RecordPropertyChanges(controller);

        controller.CurrentIndex = 1;

        Assert.Contains(nameof(SearchController.Current), changes);
        Assert.Same(controller[1], controller.Current);
    }

    [Fact]
    public void RemovingATabReportsTheCurrentTab()
    {
        // the tab control keeps the index, another tab is current then
        var controller = CreateController(3);
        controller.CurrentIndex = 1;
        var changes = RecordPropertyChanges(controller);

        controller.RemoveAt(1);

        Assert.Contains(nameof(SearchController.Current), changes);
        Assert.Same(controller[1], controller.Current);
    }

    [Fact]
    public void ClosingATabStopsItsSearch()
    {
        var controller = CreateController(2);
        var closed = controller[0];
        var kept = controller[1];

        controller.Remove(closed);

        Assert.True(closed.ResultsToken.IsCancellationRequested);
        Assert.False(kept.ResultsToken.IsCancellationRequested);
    }

    [Fact]
    public void ClosingAllTabsStopsTheirSearches()
    {
        var controller = CreateController(2);
        var tabs = new List<SearchViewModel>(controller);

        controller.Clear();

        Assert.All(tabs, tab => Assert.True(tab.ResultsToken.IsCancellationRequested));
    }

    [Fact]
    public void ClosingOtherTabsKeepsTheSearchOfTheRemainingOne()
    {
        var controller = CreateController(3);
        var kept = controller[1];
        var others = new[] { controller[0], controller[2] };

        controller.RemoveAllExcept(kept);

        Assert.Same(kept, Assert.Single(controller));
        Assert.Equal(0, controller.CurrentIndex);
        Assert.False(kept.ResultsToken.IsCancellationRequested);
        Assert.All(others, tab => Assert.True(tab.ResultsToken.IsCancellationRequested));
    }

    [Fact]
    public void MovingATabKeepsItsSearch()
    {
        var controller = CreateController(3);
        var moved = controller[0];

        controller.MoveTo(moved, controller[2]);

        Assert.Same(moved, controller[2]);
        Assert.Equal(2, controller.CurrentIndex);
        Assert.False(moved.ResultsToken.IsCancellationRequested);
    }
}
