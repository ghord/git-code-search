using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using Microsoft.WindowsAPICodePack.Dialogs;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

#pragma warning disable CA1416 // This call site is reachable on all platforms. '{0}' is only supported on: 'Windows' 7.0 and later.

namespace GitCodeSearch.ViewModels;

public class SettingsViewModel : ViewModelBase
{
    public enum SettingsSection
    {
        Repositories,
        Search,
        Branches,
        Appearance
    }

    /// <param name="Glyph">Icon of the section in the icon font.</param>
    public record SectionInfo(SettingsSection Section, string Title, string Glyph, string Description);

    public static IReadOnlyList<SectionInfo> Sections { get; } =
    [
        new(SettingsSection.Repositories, "Repositories", "", "The repositories to search; only the active ones are searched."),
        new(SettingsSection.Search, "Search", "", "How results are shown and what is reported besides the matches."),
        new(SettingsSection.Branches, "Branches", "", "Favourite branches come first in the branch list, matching branches are hidden from it."),
        new(SettingsSection.Appearance, "Appearance", "", "Themes, and the colors of the file names in the search results."),
    ];

    /// <summary>
    /// Intervals offered for the automatic fetch, in minutes.
    /// </summary>
    public static IReadOnlyList<int> DefaultAutoFetchIntervals { get; } = [5, 10, 15, 30, 60];

    private const int DefaultAutoFetchInterval = 15;

    private readonly CancellationTokenSource statusCts_ = new();
    private readonly AppTheme originalTheme_ = Settings.Current.Theme;

    public SettingsViewModel()
    {
        AddRepositoriesCommand = new RelayCommand(AddRepositories);
        RemoveRepositoriesCommand = new RelayCommand<IList>(RemoveRepositories, CanRemoveRepositories);
        RefreshStatusCommand = new RelayCommand(RefreshStatusAsync);
        FetchAllCommand = new RelayCommand(FetchAllAsync);
        OpenRepositoryFolderCommand = new RelayCommand<RepositoryViewModel>(r => ExplorerHelper.OpenFileInDefaultProgram(r.Path), r => r.Exists);
        OpenRepositoryInTerminalCommand = new RelayCommand<RepositoryViewModel>(r => ExplorerHelper.OpenFolderInWindowsTerminal(r.Path), r => r.Exists);

        AddFavouriteCommand = new RelayCommand(AddFavourite, () => !string.IsNullOrWhiteSpace(NewFavourite));
        RemoveFavouriteCommand = new RelayCommand<string>(branch => FavouriteBranches.Remove(branch));
        MoveFavouriteUpCommand = new RelayCommand<string>(branch => MoveFavourite(branch, -1), branch => FavouriteBranches.IndexOf(branch) > 0);
        MoveFavouriteDownCommand = new RelayCommand<string>(branch => MoveFavourite(branch, 1), branch => FavouriteBranches.IndexOf(branch) is int i && i >= 0 && i < FavouriteBranches.Count - 1);
        ResetInvalidBranchRegexCommand = new RelayCommand(() => InvalidBranchRegex = Settings.DefaultInvalidBranchRegex);

        OtherFilesColor = new FileColorViewModel(string.Empty, Settings.Current.OtherFilesColor, RaiseFileColorsChanged);
        SetFileColors(Settings.Current.FileColors);
        AddFileColorCommand = new RelayCommand(() => FileColors.Add(new FileColorViewModel(string.Empty, FileColor.DefaultOtherFilesColor, RaiseFileColorsChanged)));
        RemoveFileColorCommand = new RelayCommand<FileColorViewModel>(fileColor => { FileColors.Remove(fileColor); RaiseFileColorsChanged(); });

        int interval = Settings.Current.AutoFetchInterval;
        isAutoFetchEnabled_ = interval > 0;
        AutoFetchMinutes = interval > 0 ? interval : DefaultAutoFetchInterval;
        AutoFetchIntervals = [.. DefaultAutoFetchIntervals.Append(AutoFetchMinutes).Distinct().Order()];

        Repositories.CollectionChanged += Repositories_CollectionChanged;
        foreach (var repository in Repositories)
            repository.PropertyChanged += Repository_PropertyChanged;

        UpdateInvalidBranchRegex();
        RefreshStatusAsync().Forget();
        LoadBranchesAsync().Forget();
    }

    public SettingsSection SelectedSection
    {
        get => field;
        set => SetField(ref field, value);
    }

    #region Repositories

    public RepositoriesViewModel Repositories { get; } = new RepositoriesViewModel(Settings.Current.Repositories);

    public ICommand AddRepositoriesCommand { get; }
    public ICommand RemoveRepositoriesCommand { get; }
    public ICommand RefreshStatusCommand { get; }
    public ICommand FetchAllCommand { get; }
    public ICommand OpenRepositoryFolderCommand { get; }
    public ICommand OpenRepositoryInTerminalCommand { get; }

    public string RepositoryFilter
    {
        get => field;
        set
        {
            SetField(ref field, value);
            CollectionViewSource.GetDefaultView(Repositories).Filter = string.IsNullOrEmpty(value)
                ? null
                : item => item is RepositoryViewModel r && r.Path.Contains(value, StringComparison.OrdinalIgnoreCase);
        }
    } = string.Empty;

    public string RepositorySummary
    {
        get
        {
            int active = Repositories.Count(r => r.Active);
            int missing = Repositories.Count(r => !r.Exists);
            string summary = $"{Repositories.Count} {(Repositories.Count == 1 ? "repository" : "repositories")} · {active} active";
            return missing > 0 ? $"{summary} · {missing} not found" : summary;
        }
    }

    /// <summary>
    /// True when all repositories are active, false when none is, null for a mix; setting it activates or deactivates all.
    /// </summary>
    public bool? AreAllRepositoriesActive
    {
        get => Repositories.Count == 0 || Repositories.All(r => !r.Active) ? false
            : Repositories.All(r => r.Active) ? true
            : null;
        set
        {
            // a two-state check box turns the mixed state into false on a click, which activates all, as in Explorer
            bool active = value == true || AreAllRepositoriesActive == null;
            foreach (var repository in Repositories)
                repository.Active = active;
        }
    }

    public bool IsFetching
    {
        get => field;
        private set => SetField(ref field, value);
    }

    public string FetchProgress
    {
        get => field;
        private set => SetField(ref field, value);
    } = string.Empty;

    private void Repositories_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var repository in e.OldItems?.OfType<RepositoryViewModel>() ?? [])
            repository.PropertyChanged -= Repository_PropertyChanged;
        foreach (var repository in e.NewItems?.OfType<RepositoryViewModel>() ?? [])
            repository.PropertyChanged += Repository_PropertyChanged;

        RaiseRepositoryStateChanged();
    }

    private void Repository_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RepositoryViewModel.Active) or nameof(RepositoryViewModel.Path))
            RaiseRepositoryStateChanged();
    }

    private void RaiseRepositoryStateChanged()
    {
        RaisePropertyChanged(nameof(RepositorySummary));
        RaisePropertyChanged(nameof(AreAllRepositoriesActive));
    }

    private void AddRepositories()
    {
        CommonOpenFileDialog dialog = new() { IsFolderPicker = true, Title = "Folder with git repositories" };
        if (dialog.ShowDialog() == CommonFileDialogResult.Ok && dialog.FileName != null)
        {
            var gitRepositories = Repositories
                .Select(g => g.Path.ToLowerInvariant())
                .ToHashSet();

            List<string> repositories = [];
            FindRepositories(ref repositories, dialog.FileName);
            List<RepositoryViewModel> added = [];
            foreach (string repositoryPath in repositories)
            {
                if (!gitRepositories.Contains(repositoryPath.ToLowerInvariant()))
                    added.Add(new RepositoryViewModel(repositoryPath));
            }

            foreach (var repository in added)
                Repositories.Add(repository);

            if (repositories.Count == 0)
                MessageBox.Show($"There is no git repository in {dialog.FileName}.", "Add repositories");

            RefreshStatusAsync(added).Forget();
        }
    }

    private void RemoveRepositories(IList selectedItems)
    {
        foreach (var repository in selectedItems.Cast<RepositoryViewModel>().ToList())
        {
            Repositories.Remove(repository);
        }
    }

    private bool CanRemoveRepositories(IList selectedItems)
    {
        return selectedItems.Count > 0;
    }

    /// <summary>
    /// Stops the status queries and the fetch when the settings window is closed.
    /// </summary>
    public void CancelStatus() => statusCts_.Cancel();

    private Task RefreshStatusAsync() => RefreshStatusAsync([.. Repositories]);

    private async Task RefreshStatusAsync(IReadOnlyList<RepositoryViewModel> repositories)
    {
        var statuses = new RepositoryStatus?[repositories.Count];
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = RepositoryStatusViewModel.MaxParallelStatusQueries,
            CancellationToken = statusCts_.Token
        };

        try
        {
            await Parallel.ForAsync(0, repositories.Count, options, async (i, token) => statuses[i] = await repositories[i].GetStatusAsync(token));
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // a cancelled query returns null, it must not clear the previous status
        if (statusCts_.IsCancellationRequested)
            return;

        for (int i = 0; i < repositories.Count; i++)
        {
            repositories[i].Status = statuses[i];
        }
    }

    private async Task FetchAllAsync()
    {
        var repositories = Repositories.ToList();
        IsFetching = true;

        try
        {
            for (int i = 0; i < repositories.Count; i++)
            {
                FetchProgress = $"Fetching {i + 1} of {repositories.Count}: {repositories[i].Name}";
                await repositories[i].FetchAsync(statusCts_.Token);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            IsFetching = false;
            FetchProgress = string.Empty;
        }

        await RefreshStatusAsync();
    }

    private static void FindRepositories(ref List<string> repositories, string filePath)
    {
        if (Directory.Exists(Path.Combine(filePath, ".git")))
        {
            repositories.Add(filePath);
        }
        else
        {
            foreach (var directory in Directory.GetDirectories(filePath))
            {
                FindRepositories(ref repositories, directory);
            }
        }
    }

    #endregion

    #region Automatic fetch

    private bool isAutoFetchEnabled_;

    public bool IsAutoFetchEnabled
    {
        get => isAutoFetchEnabled_;
        set => SetField(ref isAutoFetchEnabled_, value);
    }

    public int AutoFetchMinutes
    {
        get => field;
        set => SetField(ref field, value);
    }

    public IReadOnlyList<int> AutoFetchIntervals { get; }

    /// <summary>
    /// The stored interval, 0 disables the automatic fetch.
    /// </summary>
    public int AutoFetchInterval => IsAutoFetchEnabled ? Math.Max(1, AutoFetchMinutes) : 0;

    #endregion

    #region Search

    public bool ShowInactiveRepositoriesInSearchResult { get; set; } = Settings.Current.ShowInactiveRepositoriesInSearchResult;
    public bool WarnOnMissingBranch { get; set; } = Settings.Current.WarnOnMissingBranch;
    public bool UseTabs { get; set; } = Settings.Current.UseTabs;
    public bool GroupResults { get; set; } = Settings.Current.GroupResults;

    #endregion

    #region Branches

    public ObservableCollection<string> FavouriteBranches { get; } = [.. Settings.Current.FavouriteBranches.Select(b => b.ToString())];

    /// <summary>
    /// Branches of the active repositories, for the suggestions and the count of hidden branches.
    /// </summary>
    public IReadOnlyList<string> AvailableBranches
    {
        get => field;
        private set
        {
            SetField(ref field, value);
            UpdateInvalidBranchRegex();
        }
    } = [];

    public string NewFavourite
    {
        get => field;
        set => SetField(ref field, value);
    } = string.Empty;

    public ICommand AddFavouriteCommand { get; }
    public ICommand RemoveFavouriteCommand { get; }
    public ICommand MoveFavouriteUpCommand { get; }
    public ICommand MoveFavouriteDownCommand { get; }
    public ICommand ResetInvalidBranchRegexCommand { get; }

    public string InvalidBranchRegex
    {
        get => field;
        set
        {
            SetField(ref field, value);
            UpdateInvalidBranchRegex();
        }
    } = Settings.Current.InvalidBranchRegex;

    public string? InvalidBranchRegexError
    {
        get => field;
        private set
        {
            SetField(ref field, value);
            RaisePropertyChanged(nameof(CanApply));
        }
    }

    public string HiddenBranchesSummary
    {
        get => field;
        private set => SetField(ref field, value);
    } = string.Empty;

    private async Task LoadBranchesAsync()
    {
        try
        {
            var branches = await Settings.Current.Repositories.GetAllBranchNamesAsync();
            AvailableBranches = [.. branches.Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception e)
        {
            System.Diagnostics.Debug.WriteLine(e);
        }
    }

    private void AddFavourite()
    {
        string branch = NewFavourite.Trim();
        if (!FavouriteBranches.Contains(branch))
            FavouriteBranches.Add(branch);
        NewFavourite = string.Empty;
    }

    private void MoveFavourite(string branch, int offset)
    {
        int index = FavouriteBranches.IndexOf(branch);
        int target = index + offset;
        if (index >= 0 && target >= 0 && target < FavouriteBranches.Count)
            FavouriteBranches.Move(index, target);
    }

    private void UpdateInvalidBranchRegex()
    {
        if (!GitCodeSearch.Model.Repositories.TryCreateInvalidBranchRegex(InvalidBranchRegex, out var regex, out var error))
        {
            InvalidBranchRegexError = error;
            HiddenBranchesSummary = string.Empty;
            return;
        }

        InvalidBranchRegexError = null;

        if (AvailableBranches.Count == 0)
        {
            HiddenBranchesSummary = string.Empty;
            return;
        }

        int hidden = regex == null ? 0 : CountMatches(regex, AvailableBranches);
        HiddenBranchesSummary = $"Hides {hidden} of {AvailableBranches.Count} branches of the active repositories";
    }

    private static int CountMatches(System.Text.RegularExpressions.Regex regex, IEnumerable<string> branches)
    {
        try
        {
            return branches.Count(regex.IsMatch);
        }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException)
        {
            return 0;
        }
    }

    #endregion

    #region Appearance

    public AppTheme Theme
    {
        get => field;
        set
        {
            SetField(ref field, value);
            // shown at once, Cancel restores the previous theme
            ThemeManager.Apply(value);
        }
    } = Settings.Current.Theme;

    public string PreviewTheme { get; set; } = Settings.Current.PreviewTheme;

    public static IReadOnlyList<string> PreviewThemes { get; } =
        ["auto", "vs", "vs-dark", "hc-black", "monokai", "github-dark", "github-light", "clouds", "clouds-midnight", "xcode-default", "pastels-on-dark"];

    #endregion

    #region File colors

    public ObservableCollection<FileColorViewModel> FileColors { get; } = [];

    /// <summary>
    /// Color of the files no rule names; its extensions are not used.
    /// </summary>
    public FileColorViewModel OtherFilesColor { get; }

    /// <summary>
    /// Number of hues in <see cref="PresetColors"/>, one column each.
    /// </summary>
    public const int PresetColorColumns = 9;

    /// <summary>
    /// Colors offered next to the hex box: blue, teal, green, gold, orange, red, pink, purple and gray,
    /// a row per shade from light to dark. The light shades suit the dark theme, the dark ones the light theme.
    /// </summary>
    public static IReadOnlyList<string> PresetColors { get; } =
    [
        "#93C5FD", "#5EEAD4", "#86EFAC", "#FDE047", "#FDBA74", "#FCA5A5", "#F9A8D4", "#C4B5FD", "#D1D5DB",
        "#60A5FA", "#2DD4BF", "#4ADE80", "#FACC15", "#FB923C", "#F87171", "#F472B6", "#A78BFA", "#9CA3AF",
        "#3B82F6", "#14B8A6", "#22C55E", "#EAB308", "#F97316", "#EF4444", "#EC4899", "#8B5CF6", "#6B7280",
        "#2563EB", "#0D9488", "#16A34A", "#CA8A04", "#EA580C", "#DC2626", "#DB2777", "#7C3AED", "#4B5563",
        "#1D4ED8", "#0F766E", "#15803D", "#A16207", "#C2410C", "#B91C1C", "#BE185D", "#6D28D9", "#374151",
    ];

    public ICommand AddFileColorCommand { get; }
    public ICommand RemoveFileColorCommand { get; }

    public static IReadOnlyList<FileColorScheme> FileColorSchemes => FileColorScheme.All;

    /// <summary>
    /// The scheme the file colors match, null for own colors; setting a scheme replaces the file colors with it.
    /// </summary>
    public FileColorScheme? SelectedScheme
    {
        get => OtherFilesColor == null ? null : FileColorSchemes.FirstOrDefault(MatchesScheme);
        set
        {
            if (value == null)
                return;

            SetFileColors(value.Colors);
            OtherFilesColor.Color = value.OtherFilesColor;
        }
    }

    public bool IsCustomScheme => SelectedScheme == null;

    private bool MatchesScheme(FileColorScheme scheme) =>
        FileColors.Count == scheme.Colors.Count
        && FileColors.Zip(scheme.Colors).All(pair => pair.First.Matches(pair.Second))
        && FileColorViewModel.SameColor(OtherFilesColor.Color, scheme.OtherFilesColor);

    public bool AreFileColorsValid => OtherFilesColor?.IsValid != false && FileColors.All(c => c.IsValid);

    private void SetFileColors(IEnumerable<FileColor> fileColors)
    {
        FileColors.Clear();
        foreach (var fileColor in fileColors)
            FileColors.Add(new FileColorViewModel(fileColor.Extensions, fileColor.Color, RaiseFileColorsChanged));
        RaiseFileColorsChanged();
    }

    private void RaiseFileColorsChanged()
    {
        RaisePropertyChanged(nameof(AreFileColorsValid));
        RaisePropertyChanged(nameof(CanApply));
        RaisePropertyChanged(nameof(SelectedScheme));
        RaisePropertyChanged(nameof(IsCustomScheme));
    }

    #endregion

    public bool CanApply => InvalidBranchRegexError == null && AreFileColorsValid;

    /// <summary>
    /// Undoes what the window applied while it was open.
    /// </summary>
    internal void RevertPreview()
    {
        ThemeManager.Apply(originalTheme_);
    }

    internal void ApplySettings()
    {
        Settings.Current.Repositories = Repositories;
        Settings.Current.ShowInactiveRepositoriesInSearchResult = ShowInactiveRepositoriesInSearchResult;
        Settings.Current.WarnOnMissingBranch = WarnOnMissingBranch;
        Settings.Current.AutoFetchInterval = AutoFetchInterval;

        Settings.Current.PreviewTheme = PreviewTheme;
        Settings.Current.Theme = Theme;
        ThemeManager.Apply(Theme);
        Settings.Current.UseTabs = UseTabs;
        Settings.Current.GroupResults = GroupResults;

        Settings.Current.FavouriteBranches = FavouriteBranches
            .Select(b => b.Trim())
            .Where(b => !string.IsNullOrEmpty(b))
            .Distinct()
            .Select(b => new Branch(b))
            .ToList();
        Settings.Current.InvalidBranchRegex = InvalidBranchRegex;

        // rules without extensions would do nothing
        Settings.Current.FileColors = [.. FileColors.Select(c => c.ToModel()).Where(c => c.Extensions.Length > 0)];
        Settings.Current.OtherFilesColor = OtherFilesColor.Color.Trim();
        Utilities.FileColors.Update(Settings.Current.FileColors, Settings.Current.OtherFilesColor);

        SettingsManager.SaveSettings();
    }
}
