using GitCodeSearch.Model;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.ViewModels;

internal class RepositoryViewModel : ViewModelBase
{
    public RepositoryViewModel(string path, bool active = false)
    {
        Path = path;
        Active = active;
    }

    public RepositoryViewModel(Repository repository)
    {
        Active = repository.Active;
        Path = repository.Path;
        Status = repository.Status;
        FetchError = repository.FetchError;
    }

    public bool Active
    {
        get => field;
        set => SetField(ref field, value);
    }

    public string Path
    {
        get => field;
        set
        {
            SetField(ref field, value);
            Exists = IsRepository();
            RaisePropertyChanged(nameof(Name));
            RaisePropertyChanged(nameof(Folder));
            RaisePropertyChanged(nameof(Exists));
        }
    }

    public string Name => System.IO.Path.GetFileName(Path.TrimEnd('\\', '/'));

    /// <summary>
    /// The folder the repository is in, shown in its own column, so a long path does not trim the name of the repository.
    /// </summary>
    public string Folder => System.IO.Path.GetDirectoryName(Path.TrimEnd('\\', '/')) ?? string.Empty;

    /// <summary>
    /// False for a path that is gone or is not a git repository, such a repository is skipped by searches.
    /// </summary>
    public bool Exists { get; private set; }

    public RepositoryStatus? Status
    {
        get => field;
        set
        {
            SetField(ref field, value);
            RaisePropertyChanged(nameof(SyncText));
            RaisePropertyChanged(nameof(ChangesText));
            RaisePropertyChanged(nameof(StateText));
            RaisePropertyChanged(nameof(PendingCount));
            RaisePropertyChanged(nameof(LastFetchText));
            RaisePropertyChanged(nameof(StatusDescription));
        }
    }

    /// <summary>
    /// Commits to pull and to push, empty when the branch is up to date.
    /// </summary>
    public string SyncText => Status is { } s
        ? string.Join(" ", new[] { s.Behind > 0 ? $"↓{s.Behind}" : null, s.Ahead > 0 ? $"↑{s.Ahead}" : null }.Where(t => t != null))
        : string.Empty;

    public string ChangesText => Status is { } s
        ? string.Join(", ", new[] { s.Changes > 0 ? $"{s.Changes} changed" : null, s.Untracked > 0 ? $"{s.Untracked} untracked" : null }.Where(t => t != null))
        : string.Empty;

    /// <summary>
    /// Commits to pull and push and the local changes in one column; a column of its own for the commits stayed empty
    /// for most repositories.
    /// </summary>
    public string StateText => string.Join("  ", new[] { SyncText, ChangesText }.Where(t => t.Length > 0));

    /// <summary>
    /// Sorts <see cref="StateText"/>: the repositories with the most to pull, push or commit first when sorted descending.
    /// </summary>
    public int PendingCount => Status is { } s ? s.Behind + s.Ahead + s.Changes + s.Untracked : 0;

    public string LastFetchText => Status?.LastFetch is DateTime lastFetch ? FormatRelative(DateTime.Now - lastFetch) : string.Empty;

    public string? StatusDescription => !Exists ? "The folder does not exist or is not a git repository"
        : FetchError != null ? $"{Status?.Description}{Environment.NewLine}{Environment.NewLine}Fetch failed:{Environment.NewLine}{FetchError}".TrimStart()
        : Status?.Description;

    /// <summary>
    /// Why the last fetch in the settings failed, null when it succeeded.
    /// </summary>
    public string? FetchError
    {
        get => field;
        private set
        {
            SetField(ref field, value);
            RaisePropertyChanged(nameof(StatusDescription));
        }
    }

    public static string FormatRelative(TimeSpan age) => age switch
    {
        { TotalMinutes: < 1 } => "just now",
        { TotalHours: < 1 } => Plural((int)age.TotalMinutes, "minute"),
        { TotalDays: < 1 } => Plural((int)age.TotalHours, "hour"),
        { TotalDays: < 30 } => Plural((int)age.TotalDays, "day"),
        _ => Plural((int)(age.TotalDays / 30), "month")
    };

    private static string Plural(int count, string unit) => $"{count} {unit}{(count == 1 ? "" : "s")} ago";

    /// <summary>
    /// Unlike the status bar, the settings query inactive repositories too.
    /// </summary>
    public async Task<RepositoryStatus?> GetStatusAsync(CancellationToken token)
    {
        return IsRepository() ? await RepositoryStatusViewModel.GetStatusAsync(new Repository(Path, Active), token).ConfigureAwait(true) : null;
    }

    public async Task FetchAsync(CancellationToken token)
    {
        if (!IsRepository())
            return;

        FetchError = await new Repository(Path, Active).FetchAsync(token)
            .ConfigureAwait(true);
    }

    private bool IsRepository() => Repository.IsGitRepository(Path);
}

internal class RepositoriesViewModel : ObservableCollection<RepositoryViewModel>
{
    public RepositoriesViewModel(List<Repository> repositories)
    {
        foreach(var repository in repositories)
        {
            Add(new RepositoryViewModel(repository));
        }
    }

    public static implicit operator Repositories(RepositoriesViewModel viewModel)
    {
        var repositories = new Repositories();
        foreach (var repository in viewModel)
        {
            repositories.Add(new Repository(repository.Path, repository.Active));
        }
        return repositories;
    }
}
