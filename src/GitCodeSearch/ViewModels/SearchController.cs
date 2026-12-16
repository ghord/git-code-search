using GitCodeSearch.Model;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;

namespace GitCodeSearch.ViewModels;

internal class SearchController(Action<Repository?> OnRepositorySearch, IPreviewHost PreviewHost) : ObservableCollection<SearchViewModel>
{
    public string SearchText 
    { 
        get => field;
        set
        {
            field = value;
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(SearchText)));
        }
    } = string.Empty;

    public string Author
    {
        get => field;
        set
        {
            field = value;
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Author)));
        }
    } = string.Empty;

    public int CurrentIndex 
    { 
        get => field;
        set
        {
            field = value;
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(CurrentIndex)));
            // bound too, e.g. as the parameter of Ctrl+W
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Current)));
        }
    } = -1;

    /// <summary>
    /// The shown tab, null when there is none.
    /// </summary>
    public SearchViewModel? Current => CurrentIndex >= 0 && CurrentIndex < Count ? this[CurrentIndex] : null;

    public async Task SearchAsync(CancellationToken cancellationToken)
    {
        await GetOrAddSearchViewModel().SearchAsync(cancellationToken)
            .ConfigureAwait(true);
    }

    /// <summary>
    /// Whether the headers of the tabs are shown: each search has a tab of its own (a setting).
    /// </summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Bound in XAML and raised by PropertyChanged, a binding finds neither on a static property.")]
    public bool AreTabsShown => Settings.Current.UseTabs;

    public void UpdateTabsVisibility()
    {
        foreach (var searchViewModel in this)
        {
            searchViewModel.TabVisibility = Settings.Current.UseTabs ? Visibility.Visible : Visibility.Collapsed;
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(AreTabsShown)));
    }

    /// <summary>
    /// Draws the results again, e.g. after the file colors changed.
    /// </summary>
    public void RefreshResults()
    {
        foreach (var searchViewModel in this)
        {
            CollectionViewSource.GetDefaultView(searchViewModel.Results).Refresh();
        }
    }

    public void UpdateGrouping()
    {
        foreach (var searchViewModel in this)
        {
            searchViewModel.UpdateGrouping();
        }
    }

    private SearchViewModel GetOrAddSearchViewModel()
    {
        SearchViewModel searchViewModel;
        int index;

        if (Settings.Current.UseTabs)
        {
            index = FindIndex(r => r.Search == SearchText && r.Author == Author);
            if (index != -1)
            {
                searchViewModel = ReuseSearchSearchViewModel(index);
            }
            else
            {
                searchViewModel = AddSearchViewModel();
                index = Count - 1;
            }
        }
        else
        {
            index = 0;
            if (this.Any())
            {
                searchViewModel = ReuseSearchSearchViewModel(index);
            }
            else
            {
                searchViewModel = AddSearchViewModel();
            }
        }

        CurrentIndex = index;

        return searchViewModel;
    }

    internal void MoveTo(SearchViewModel source, SearchViewModel target)
    {
        int sourceIndex = IndexOf(source);
        int targetIndex = IndexOf(target);

        if (sourceIndex < 0 || targetIndex < 0)
            return;

        // a move, not a removal: the search running in the tab goes on
        Move(sourceIndex, targetIndex);
        CurrentIndex = targetIndex;
    }

    internal void RemoveAllExcept(SearchViewModel searchResultViewModel)
    {
        for (int index = Count - 1; index >= 0; index--)
        {
            if (this[index] != searchResultViewModel)
                RemoveAt(index);
        }

        CurrentIndex = IndexOf(searchResultViewModel);
    }

    /// <summary>
    /// A closed tab stops its search, which would go on filling results nobody sees.
    /// </summary>
    protected override void RemoveItem(int index)
    {
        var removed = this[index];
        base.RemoveItem(index);
        removed.Close();
    }

    protected override void ClearItems()
    {
        var removed = this.ToList();
        base.ClearItems();

        foreach (var searchViewModel in removed)
            searchViewModel.Close();
    }

    protected override void OnCollectionChanged(System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        base.OnCollectionChanged(e);
        // another tab can be at the current index now, or none
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Current)));
    }

    private SearchViewModel AddSearchViewModel()
    {
        var searchResults = new SearchViewModel(SearchText, Author, OnRepositorySearch, PreviewHost);
        Add(searchResults);
        return searchResults;
    }

    private SearchViewModel ReuseSearchSearchViewModel(int index)
    {
        SearchViewModel searchResults = this[index];
        searchResults.Initialize(SearchText, Author);
        return searchResults;
    }

    private int FindIndex(Func<SearchViewModel, bool> predicate)
    {
        for (int index = 0; index < Count; index++)
        {
            if (predicate(this[index]))
                return index;
        }

        return -1;
    }
}
