using GitCodeSearch.Model;
using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using GitCodeSearch.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace GitCodeSearch.ViewModels;

internal class MainViewModel : ViewModelBase, IPreviewHost
{
    public MainViewModel()
    {
        SearchController = new SearchController(UpdateCurrentRepository, this);
        TogglePreviewCommand = new RelayCommand(() => IsPreviewVisible = !IsPreviewVisible);

        SearchCommand = new SelfCancelledCommand(SearchAsync, CanSearch);
        SettingsCommand = new RelayCommand(SettingsAsync);
        FetchAllCommand = new RelayCommand(FetchAllAsync);
        SaveResultsCommand = new RelayCommand(SaveResultsAsync, () => SearchController.Any());
        CloseTabCommand = new RelayCommand<SearchViewModel>(CloseTab);
        CloseOtherTabsCommand = new RelayCommand<SearchViewModel>(CloseOtherTabs, (s) => SearchController.Count > 1);
        CloseAllTabsCommand = new RelayCommand(CloseAllTabs);
        RepositoryStatus = new RepositoryStatusViewModel(() => !FetchAllCommand.IsRunning);

        // the file names get colors readable on the background of the new theme; the main window lives as long as the application
        ThemeManager.ThemeChanged += SearchController.RefreshResults;

        UpdateBranchesAsync().Forget();
        RepositoryStatus.StartAsync().Forget();
    }

    #region Preview pane

    public bool IsPreviewVisible
    {
        get => Settings.Current.ShowPreview;
        set => SetField(ref Settings.Current.ShowPreview, value);
    }

    public PreviewViewModel? FilePreview
    {
        get => field;
        private set => SetField(ref field, value);
    }

    public DiffPreviewViewModel? DiffPreview
    {
        get => field;
        private set => SetField(ref field, value);
    }

    /// <summary>
    /// Which of the two editors is shown; each keeps its own web view, so switching does not reload Monaco.
    /// </summary>
    public bool IsFilePreviewShown => Preview is PreviewViewModel;
    public bool IsDiffPreviewShown => Preview is DiffPreviewViewModel;
    public bool IsPreviewEmpty => Preview == null;

    public ViewModelBase? Preview
    {
        get => field;
        private set
        {
            SetField(ref field, value);
            RaisePropertyChanged(nameof(IsFilePreviewShown));
            RaisePropertyChanged(nameof(IsDiffPreviewShown));
            RaisePropertyChanged(nameof(IsPreviewEmpty));
            RaisePropertyChanged(nameof(PreviewTitle));
            RaisePropertyChanged(nameof(PreviewFileName));
            RaisePropertyChanged(nameof(PreviewDetails));
        }
    }

    /// <summary>
    /// First in the header of the preview, so a long path trims its directory rather than the name of the file.
    /// </summary>
    public string PreviewFileName => Preview switch
    {
        PreviewViewModel file => SplitPath(file.SearchResult.Path).Name,
        DiffPreviewViewModel diff => SplitPath(diff.SearchResult.Path).Name,
        _ => string.Empty
    };

    /// <summary>
    /// Where the previewed file is, after its name; the commit of a change comes first, its directory last.
    /// </summary>
    public string PreviewDetails => Preview switch
    {
        PreviewViewModel file => $"{file.SearchResult.Query.Repository.Name}  {SplitPath(file.SearchResult.Path).Directory}",
        DiffPreviewViewModel diff => $"{diff.SearchResult.Hash}  {diff.SearchResult.Message}  {SplitPath(diff.SearchResult.Path).Directory}",
        _ => string.Empty
    };

    /// <summary>
    /// Keeps the slashes of git paths, which <see cref="Path.GetDirectoryName(string)"/> would turn into backslashes.
    /// </summary>
    internal static (string Name, string Directory) SplitPath(string path)
    {
        int slash = path.LastIndexOfAny(['/', '\\']);
        return slash < 0 ? (path, string.Empty) : (path[(slash + 1)..], path[..slash]);
    }

    public string PreviewTitle => Preview switch
    {
        PreviewViewModel file => $"{file.SearchResult.Query.Repository.Name}  {file.SearchResult.Path}",
        DiffPreviewViewModel diff => $"{diff.SearchResult.Hash}  {diff.SearchResult.Path}  {diff.SearchResult.Message}",
        _ => string.Empty
    };

    public ICommand TogglePreviewCommand { get; }

    public void ShowPreview(ViewModelBase? preview, bool reveal)
    {
        switch (preview)
        {
            case PreviewViewModel file:
                FilePreview = file;
                break;
            case DiffPreviewViewModel diff:
                DiffPreview = diff;
                break;
        }

        Preview = preview;

        if (reveal)
            IsPreviewVisible = true;
    }

    #endregion

    public bool IsCaseSensitive
    {
        get => Settings.Current.IsCaseSensitive;
        set => SetField(ref Settings.Current.IsCaseSensitive, value);
    }

    public bool IsRegex
    {
        get => Settings.Current.IsRegex;
        set => SetField(ref Settings.Current.IsRegex, value);
    }

    public bool IsWholeWord
    {
        get => Settings.Current.IsWholeWord;
        set => SetField(ref Settings.Current.IsWholeWord, value);
    }

    public bool IsWholeWordAvailable => SearchType == SearchType.FileContent;

    public ICommand ToggleCaseSensitiveCommand => field ??= new RelayCommand(() => IsCaseSensitive = !IsCaseSensitive);
    public ICommand ToggleRegexCommand => field ??= new RelayCommand(() => IsRegex = !IsRegex);
    public ICommand ToggleWholeWordCommand => field ??= new RelayCommand(() => IsWholeWord = !IsWholeWord, () => IsWholeWordAvailable);
    public ICommand SetSearchTypeCommand => field ??= new RelayCommand<SearchType>(type => SearchType = type);

    public Branch Branch
    {
        get => Settings.Current.Branch;
        set => SetField(ref Settings.Current.Branch, value);
    }

    public SearchType SearchType
    {
        get => Settings.Current.SearchType;
        set
        {
            SetField(ref Settings.Current.SearchType, value);
            RaisePropertyChanged(nameof(IsAuthorVisible));
            RaisePropertyChanged(nameof(IsWholeWordAvailable));
            RaisePropertyChanged(nameof(IsFileFilterVisible));
            RaisePropertyChanged(nameof(SearchPlaceholder));
        }
    }

    /// <summary>
    /// Shown in the empty search box: what the search looks through, so the scope is known before the first search.
    /// </summary>
    public string SearchPlaceholder
    {
        get
        {
            string what = SearchType switch
            {
                SearchType.CommitMessage => "Search commit messages",
                SearchType.CodeHistory => "Find commits which changed the text",
                _ => "Search file content",
            };
            int active = Settings.Current.Repositories.Count(r => r.Active);
            return $"{what} in {TextFormat.Plural(active, "repository", "repositories")}";
        }
    }

    public string Pattern
    {
        get => Settings.Current.Pattern;
        set => SetField(ref Settings.Current.Pattern, value);
    }

    public bool IsFileFilterVisible => SearchType is SearchType.FileContent or SearchType.CodeHistory;

    public bool IsAuthorVisible =>SearchType is SearchType.CommitMessage or SearchType.CodeHistory;

    public Repository? CurrentRepository
    {
        get => field;
        set => SetField(ref field, value);
    }

    public ObservableCollection<string> SearchHistory
    {
        get => field;
        set => SetField(ref field, value);
    } = new(Settings.Current.SearchHistory);

    public SearchController SearchController { get; }
    public RepositoryStatusViewModel RepositoryStatus { get; }
    public ObservableCollection<Branch> Branches { get; } = [Branch.Empty];

    public async Task UpdateBranchesAsync()
    {
        var currentBranch = Branch;
        var branches = await Settings.Current.Repositories.GetAllBranchesAsync()
            .ConfigureAwait(true);

        Branches.Clear();
        Branches.Add(Branch.Empty);

        foreach (var branch in Settings.Current.FavouriteBranches)
        {
            branch.IsFavourite = true;
            Branches.Add(branch);
            branches.Remove(branch);
        }

        foreach (var branch in branches.OrderBy(branch => branch.ToUpperInvariant()))
        {
            Branches.Add(new Branch(branch));
        }

        Branch = Branches.FirstOrDefault(b => string.Equals(b, currentBranch, StringComparison.Ordinal)) ?? Branch.Empty;
    }

    private void UpdateCurrentRepository(Repository? repository)
    {
        CurrentRepository = repository;

        if (repository != null)
            ProcessedRepositories = Math.Min(ProcessedRepositories + 1, RepositoryCount);
    }

    /// <summary>
    /// Progress of the running search or fetch, which go through the repositories one by one.
    /// </summary>
    public int ProcessedRepositories
    {
        get => field;
        private set => SetField(ref field, value);
    }

    public int RepositoryCount
    {
        get => field;
        private set => SetField(ref field, value);
    }

    private void StartRepositoryProgress()
    {
        RepositoryCount = Settings.Current.Repositories.Count;
        ProcessedRepositories = 0;
    }

    #region Commands declaration and methods

    public RelayCommand SearchCommand { get; }
    public ICommand SettingsCommand { get; }
    public RelayCommand FetchAllCommand { get; }
    public ICommand SaveResultsCommand { get; }
    public ICommand CloseTabCommand { get; }
    public ICommand CloseOtherTabsCommand { get; }
    public ICommand CloseAllTabsCommand { get; }

    private async Task SearchAsync(CancellationToken cancellationToken)
    {
        UpdateSearchHistory();
        ShowPreview(null, reveal: false);
        StartRepositoryProgress();
        await SearchController.SearchAsync(cancellationToken)
            .ConfigureAwait(true);
    }

    public bool CanSearch()
    {
        return SearchType == SearchType.CommitMessage
            ? !string.IsNullOrEmpty(SearchController.SearchText) || !string.IsNullOrEmpty(SearchController.Author)
            : !string.IsNullOrEmpty(SearchController.SearchText);
    }

    private async Task SettingsAsync()
    {
        var viewModel = new SettingsViewModel();
        var view = new SettingsView { DataContext = viewModel };

        var size = Settings.Current.SettingsWindow;
        bool accepted = DialogHelper.ShowDialog(view, "Settings", size?.Width ?? 1000, size?.Height ?? 640, 760, 480,
            window => Settings.Current.SettingsWindow = window.WindowState == WindowState.Normal
                ? new WindowPlacement(0, 0, window.ActualWidth, window.ActualHeight, false)
                : new WindowPlacement(0, 0, window.RestoreBounds.Width, window.RestoreBounds.Height, true));
        viewModel.CancelStatus();

        if (!accepted)
        {
            viewModel.RevertPreview();
        }
        else
        {
            viewModel.ApplySettings();
            RaisePropertyChanged(nameof(SearchPlaceholder));
            await UpdateBranchesAsync()
                .ConfigureAwait(true);
            SearchController.UpdateTabsVisibility();
            SearchController.UpdateGrouping();
            SearchController.RefreshResults();
            RepositoryStatus.UpdateAutoFetch();
        }

        // a fetch in the settings changes the status even when they are cancelled
        await RepositoryStatus.RefreshAsync()
            .ConfigureAwait(true);
    }

    private async Task FetchAllAsync(CancellationToken cancellationToken)
    {
        RepositoryStatus.CancelAutoFetch();
        StartRepositoryProgress();
        await Settings.Current.Repositories.FetchAllAsync(UpdateCurrentRepository, cancellationToken)
            .ConfigureAwait(true);
        await RepositoryStatus.RefreshAsync()
            .ConfigureAwait(true);
    }

    private async Task SaveResultsAsync()
    {
        try
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "Text file|*.txt|Markdown with remote links|*.md" };
            if (SearchController.Current is { } search && dialog.ShowDialog(Application.Current.MainWindow) == true)
            {
                List<ISearchResult> results = [.. search.Results];

                if (string.Equals(Path.GetExtension(dialog.FileName), ".md", StringComparison.OrdinalIgnoreCase))
                {
                    // true also inside: the outer await would capture no context on the thread pool
                    await File.WriteAllTextAsync(dialog.FileName, await MarkdownExporter.ExportAsync(search.Search, search.Author, results).ConfigureAwait(true))
                        .ConfigureAwait(true);
                }
                else
                {
                    await File.WriteAllLinesAsync(dialog.FileName, results.Select(r => r.ToString() ?? string.Empty))
                        .ConfigureAwait(true);
                }
            }
        }
        // any other error (e.g. of git, for the remote links) is reported by the command
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            MessageBox.Show(e.ToString());
        }
    }

    private void UpdateSearchHistory()
    {
        Settings.Current.SearchHistory.Add(SearchController.SearchText);
        SearchHistory = [with(Settings.Current.SearchHistory)];
    }

    /// <summary>
    /// A closed tab stops its own search (<see cref="SearchViewModel.Close"/>), also when another tab is shown.
    /// </summary>
    internal void CloseTab(SearchViewModel searchResultViewModel)
    {
        SearchController.Remove(searchResultViewModel);
    }

    private void CloseOtherTabs(SearchViewModel searchViewModel)
    {
        SearchController.RemoveAllExcept(searchViewModel);
    }

    private void CloseAllTabs()
    {
        SearchController.Clear();
    }
    #endregion
}
