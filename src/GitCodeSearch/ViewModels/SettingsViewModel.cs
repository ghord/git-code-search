using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using Microsoft.WindowsAPICodePack.Dialogs;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

#pragma warning disable CA1416 // This call site is reachable on all platforms. '{0}' is only supported on: 'Windows' 7.0 and later.

namespace GitCodeSearch.ViewModels;

public class SettingsViewModel : ViewModelBase
{
    public enum SettingsSection
    {
        [Description("Git")]
        Git,

        [Description("User interface")]
        UserInterface,

        [Description("Branches")]
        Branches
    }

    public SettingsViewModel()
    {
        AddRepositoriesCommand = new RelayCommand(AddRepositories);
        RemoveRepositoriesCommand = new RelayCommand<IList>(RemoveRepositories, CanRemoveRepositories);
        ActivateAllRepositoriesCommand = new RelayCommand<bool?>(ActivateAllRepositories);
        RefreshStatusCommand = new RelayCommand(RefreshStatusAsync);
        FetchAllCommand = new RelayCommand(FetchAllAsync);

        _ = RefreshStatusAsync();
    }

    private readonly CancellationTokenSource statusCts_ = new();

    // Git section
    public RepositoriesViewModel Repositories { get; set; } = new RepositoriesViewModel(Settings.Current.Repositories);
    public bool ShowInactiveRepositoriesInSearchResult { get; set; } = Settings.Current.ShowInactiveRepositoriesInSearchResult;
    public bool WarnOnMissingBranch { get; set; } = Settings.Current.WarnOnMissingBranch;
    public int AutoFetchInterval { get; set; } = Settings.Current.AutoFetchInterval;
    public ICommand AddRepositoriesCommand { get; }
    public ICommand RemoveRepositoriesCommand { get; }
    public ICommand ActivateAllRepositoriesCommand { get; }
    public ICommand RefreshStatusCommand { get; }
    public ICommand FetchAllCommand { get; }

    // User interface section
    public string PreviewTheme { get; set; } = Settings.Current.PreviewTheme;
    public AppTheme Theme { get; set; } = Settings.Current.Theme;
    public bool UseTabs { get; set; } = Settings.Current.UseTabs;
    public bool GroupResults { get; set; } = Settings.Current.GroupResults;

    // Branches section
    public string FavouriteBranches { get; set; } = string.Join("\r\n", Settings.Current.FavouriteBranches);
    public string InvalidBranchRegex { get; set; } = Settings.Current.InvalidBranchRegex;

    public static IEnumerable<SettingsSection> SettingsSections => Enum.GetValues<SettingsSection>();

    internal void ApplySettings()
    {
        Settings.Current.Repositories = Repositories;
        Settings.Current.ShowInactiveRepositoriesInSearchResult = ShowInactiveRepositoriesInSearchResult;
        Settings.Current.WarnOnMissingBranch = WarnOnMissingBranch;
        Settings.Current.AutoFetchInterval = Math.Max(0, AutoFetchInterval);

        Settings.Current.PreviewTheme = PreviewTheme;
        Settings.Current.Theme = Theme;
        ThemeManager.Apply(Theme);
        Settings.Current.UseTabs = UseTabs;
        Settings.Current.GroupResults = GroupResults;

        Settings.Current.FavouriteBranches = FavouriteBranches
            .Split("\r\n")
            .Where(b => !string.IsNullOrEmpty(b))
            .Distinct()
            .Select(b => new Branch(b))
            .ToList();
        Settings.Current.InvalidBranchRegex = InvalidBranchRegex;

        SettingsManager.SaveSettings();
    }

    private void AddRepositories()
    {
        CommonOpenFileDialog dialog = new() { IsFolderPicker = true };
        if (dialog.ShowDialog() == CommonFileDialogResult.Ok)
        {
            if (dialog.FileName != null)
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

                _ = RefreshStatusAsync(added);
            }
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

    private void ActivateAllRepositories(bool? active)
    {
        foreach (var repository in Repositories)
        {
            repository.Active = active == true;
        }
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
        try
        {
            foreach (var repository in Repositories.ToList())
            {
                await repository.FetchAsync(statusCts_.Token);
            }
        }
        catch (OperationCanceledException)
        {
            return;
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
}
