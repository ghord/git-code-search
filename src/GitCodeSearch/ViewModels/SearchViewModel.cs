using GitCodeSearch.Model;
using GitCodeSearch.Search;
using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using GitCodeSearch.Views;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace GitCodeSearch.ViewModels;

public class SearchViewModel : ViewModelBase
{
    private static readonly PreviewView previewView_ = new();
    private static readonly DiffPreviewView diffPreviewView_ = new();

    public SearchViewModel(string searchText, string author, Action<Repository?> onRepositorySearch)
    {
        OnRepositorySearch = onRepositorySearch;
        Initialize(searchText, author);

        ShowPreviewCommand = new RelayCommand<FileContentSearchResult>(ShowPreviewAsync);
        OpenFileCommand = new RelayCommand<FileContentSearchResult>(OpenFile);
        ViewFileInRemoteCommand = new RelayCommand<FileContentSearchResult>(ViewFileInRemoteAsync);
        CopyPathCommand = new RelayCommand<FileContentSearchResult>(CopyPath);
        RevealInExplorerCommand = new RelayCommand<FileContentSearchResult>(RevealInExplorer);
        CopyHashCommand = new RelayCommand<CommitMessageSearchResult>(CopyHash);
        OpenSolutionCommand = new RelayCommand<FileContentSearchResult>(OpenSolution);
        SearchRepositoryCommand = new RelayCommand<InactiveRepositorySearchResult>(SearchRepositoryAsync);
        ShowCommitCommand = new RelayCommand<CommitMessageSearchResult>(ShowCommitAsync);
        ActivateRepositoryCommand = new RelayCommand<InactiveRepositorySearchResult>(ActivateRepositoryAsync);
        ShowDiffCommand = new RelayCommand<CodeHistorySearchResult>(ShowDiffAsync);
        ViewHistoryFileInRemoteCommand = new RelayCommand<CodeHistorySearchResult>(ViewHistoryFileInRemoteAsync);
        CopyHistoryPathCommand = new RelayCommand<CodeHistorySearchResult>(CopyHistoryPath);
        OpenRepositoryInCursorCommand = new RelayCommand<Repository>(OpenRepositoryInCursor);
        OpenRepositoryInTerminalCommand = new RelayCommand<Repository>(OpenRepositoryInTerminal);

        UpdateGrouping();
    }

    public bool IsGrouped
    {
        get => field;
        private set => SetField(ref field, value);
    }

    public void UpdateGrouping()
    {
        var groupDescriptions = CollectionViewSource.GetDefaultView(Results).GroupDescriptions;
        groupDescriptions.Clear();

        if (Settings.Current.GroupResults)
        {
            groupDescriptions.Add(new RepositoryGroupDescription());
            groupDescriptions.Add(new FileGroupDescription());
        }

        IsGrouped = Settings.Current.GroupResults;
    }

    [MemberNotNull(nameof(SearchEngine))]
    public void Initialize(string searchText, string author)
    {
        Search = searchText;
        Author = author;
        Results.Clear();
        SearchEngine = new SearchEngine(Search, Author, Results, OnRepositorySearch);
    }

    private SearchEngine SearchEngine { get; set; }

    public string Search
    {
        get => field;
        set => SetField(ref field, value);
    } = string.Empty;

    public string Author
    {
        get => field;
        set => SetField(ref field, value);
    } = string.Empty;

    public ObservableCollection<ISearchResult> Results
    {
        get => field;
        set => SetField(ref field, value);
    } = [];

    public Visibility TabVisibility
    {
        get => field;
        set => SetField(ref field, value);
    } = Settings.Current.UseTabs ? Visibility.Visible : Visibility.Collapsed;

    public ICommand ShowPreviewCommand { get; }
    public ICommand OpenFileCommand { get; }
    public ICommand ViewFileInRemoteCommand { get; }
    public ICommand CopyPathCommand { get; }
    public ICommand RevealInExplorerCommand { get; }
    public ICommand CopyHashCommand { get; }
    public ICommand OpenSolutionCommand { get; }
    public ICommand SearchRepositoryCommand { get; }
    public ICommand ShowCommitCommand { get; }
    public ICommand ActivateRepositoryCommand { get; }
    public ICommand ShowDiffCommand { get; }
    public ICommand ViewHistoryFileInRemoteCommand { get; }
    public ICommand CopyHistoryPathCommand { get; }
    public ICommand OpenRepositoryInCursorCommand { get; }
    public ICommand OpenRepositoryInTerminalCommand { get; }

    public Action<Repository?> OnRepositorySearch { get; internal set; }

    /// <summary>
    /// Raised by the preview to move from its result to the next (1) or previous (-1) result in display order.
    /// </summary>
    public event Action<ISearchResult, int>? AdjacentResultRequested;

    public async Task SearchAsync(CancellationToken cancellationToken) => await SearchEngine.SearchAsync(cancellationToken);

    /// <summary>
    /// Runs the default (double click) action of the result.
    /// </summary>
    public void OpenResult(ISearchResult result)
    {
        ICommand? command = result switch
        {
            FileContentSearchResult => ShowPreviewCommand,
            CodeHistorySearchResult => ShowDiffCommand,
            CommitMessageSearchResult => ShowCommitCommand,
            InactiveRepositorySearchResult => SearchRepositoryCommand,
            _ => null
        };

        if (command?.CanExecute(result) == true)
            command.Execute(result);
    }

    /// <summary>
    /// Shows the result in the preview window if the window for its type is already open.
    /// </summary>
    public void UpdateOpenPreview(ISearchResult result)
    {
        if ((result is FileContentSearchResult && DialogHelper.IsWindowOpen(previewView_))
            || (result is CodeHistorySearchResult && DialogHelper.IsWindowOpen(diffPreviewView_)))
        {
            OpenResult(result);
        }
    }

    private async Task ShowPreviewAsync(FileContentSearchResult searchResult, CancellationToken cancellationToken)
    {
        var hits = Results.OfType<FileContentSearchResult>()
            .Where(r => r.Query == searchResult.Query && r.Path == searchResult.Path)
            .OrderBy(r => r.Line)
            .ToList();
        var navigate = (int direction) => AdjacentResultRequested?.Invoke(searchResult, direction);

        string content = previewView_.DataContext is PreviewViewModel previous && previous.IsSameFile(searchResult)
            ? previous.Content
            : await searchResult.GetFileContentAsync(cancellationToken);

        previewView_.DataContext = new PreviewViewModel(searchResult, content, hits, navigate);
        DialogHelper.ShowWindow(previewView_, searchResult.Path);
    }

    private void OpenFile(FileContentSearchResult searchResult)
    {
        ExplorerHelper.OpenFileInDefaultProgram(searchResult.FullPath);
    }

    private async Task ViewFileInRemoteAsync(FileContentSearchResult searchResult)
    {
        string url = await searchResult.GetFileRemotePathAsync();
        ExplorerHelper.OpenUrlInDefaultBrowser(url);
    }

    private void CopyPath(FileContentSearchResult searchResult)
    {
        try
        {
            Clipboard.SetText(new Uri(searchResult.FullPath).LocalPath);
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
    }

    private void RevealInExplorer(FileContentSearchResult searchResult)
    {
        var filePath = searchResult.FullPath;

        if (!File.Exists(filePath))
        {
            MessageBox.Show($"File {filePath} does not exist");
            return;
        }

        if (Path.GetDirectoryName(filePath) is string directory && Path.GetFileName(filePath) is string fileName)
        {
            ExplorerHelper.OpenFolderAndSelectItem(directory, fileName);
        }
    }

    private void CopyHash(CommitMessageSearchResult searchResult)
    {
        Clipboard.SetText(searchResult.Hash);
    }

    private void OpenSolution(FileContentSearchResult searchResult)
    {
        var directory = Directory.GetParent(searchResult.FullPath);
        while (directory != null)
        {
            if (directory.Exists)
            {
                var files = directory.GetFiles("*.sln");
                if (files.Length != 0)
                {
                    ExplorerHelper.OpenFileInDefaultProgram(files[0].FullName);
                    return;
                }
            }
            directory = directory.Parent;
        }

        MessageBox.Show($"There is no solution file in parent directories");
    }

    private async void ShowCommitAsync(CommitMessageSearchResult searchResult)
    {
        string url = await searchResult.GetCommitRemotePathAsync();
        ExplorerHelper.OpenUrlInDefaultBrowser(url);
    }

    private async Task ShowDiffAsync(CodeHistorySearchResult searchResult, CancellationToken cancellationToken)
    {
        var (original, modified) = await searchResult.GetFileChangeAsync(cancellationToken);
        diffPreviewView_.DataContext = new DiffPreviewViewModel(searchResult, original, modified);
        DialogHelper.ShowWindow(diffPreviewView_, $"{searchResult.Hash} {searchResult.Path} - {searchResult.Message}", 1200, 700);
    }

    private async Task ViewHistoryFileInRemoteAsync(CodeHistorySearchResult searchResult)
    {
        string url = await searchResult.GetFileRemotePathAsync();
        ExplorerHelper.OpenUrlInDefaultBrowser(url);
    }

    private void CopyHistoryPath(CodeHistorySearchResult searchResult)
    {
        try
        {
            Clipboard.SetText(new Uri(searchResult.FullPath).LocalPath);
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
    }

    private void OpenRepositoryInCursor(Repository repository) =>
        OpenRepositoryIn(repository, ExplorerHelper.OpenFolderInCursor, "Cursor");

    private void OpenRepositoryInTerminal(Repository repository) =>
        OpenRepositoryIn(repository, ExplorerHelper.OpenFolderInWindowsTerminal, "Windows Terminal");

    private static void OpenRepositoryIn(Repository repository, Func<string, bool> open, string application)
    {
        if (!Directory.Exists(repository.Path))
        {
            MessageBox.Show($"Directory {repository.Path} does not exist");
            return;
        }

        if (!open(repository.Path))
        {
            MessageBox.Show($"{application} could not be started. Make sure it is installed.");
        }
    }

    private async Task SearchRepositoryAsync(InactiveRepositorySearchResult searchResult, CancellationToken cancellationToken)
    {
        int index = Results.IndexOf(searchResult);
        await SearchEngine.SearchRepositoryAsync(searchResult.Repository, index, cancellationToken);
    }

    private async Task ActivateRepositoryAsync(InactiveRepositorySearchResult searchResult, CancellationToken cancellationToken)
    {
        searchResult.Repository.Active = true;

        foreach (var repository in Settings.Current.Repositories)
        {
            if (string.Equals(repository.Path, searchResult.Repository.Path, StringComparison.OrdinalIgnoreCase))
                repository.Active = true;
        }

        SettingsManager.SaveSettings();

        await SearchRepositoryAsync(searchResult, cancellationToken);
    }
}
