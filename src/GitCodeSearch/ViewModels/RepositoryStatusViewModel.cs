using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;
using static GitCodeSearch.Utilities.TextFormat;

namespace GitCodeSearch.ViewModels;

internal class RepositoryStatusViewModel : ViewModelBase
{
    private static readonly TimeSpan ActivationRefreshInterval = TimeSpan.FromSeconds(10);
    internal const int MaxParallelStatusQueries = 4;

    /// <summary>
    /// A fetch in the background which takes longer most likely waits for an answer, see <see cref="Repository.NonInteractiveEnvironment"/>.
    /// </summary>
    private static readonly TimeSpan AutoFetchTimeout = TimeSpan.FromMinutes(5);

    private readonly Func<bool> canAutoFetch_;
    private readonly DispatcherTimer autoFetchTimer_ = new();
    private CancellationTokenSource? autoFetchCts_;
    private bool isRefreshing_;
    private bool isRefreshPending_;
    private DateTime lastRefresh_ = DateTime.MinValue;

    /// <param name="canAutoFetch">Returns false while another fetch is running.</param>
    public RepositoryStatusViewModel(Func<bool> canAutoFetch)
    {
        canAutoFetch_ = canAutoFetch;
        autoFetchTimer_.Tick += AutoFetchTimer_Tick;
        RefreshCommand = new RelayCommand(RefreshAsync);
        CancelAutoFetchCommand = new RelayCommand(CancelAutoFetch);
        UpdateAutoFetch();
    }

    public ObservableCollection<Repository> Repositories { get; } = [];

    public ICommand RefreshCommand { get; }
    public ICommand CancelAutoFetchCommand { get; }

    public bool HasStatus { get => field; private set => SetField(ref field, value); }
    public bool NeedsAttention { get => field; private set => SetField(ref field, value); }
    public string Summary { get => field; private set => SetField(ref field, value); } = string.Empty;
    public bool IsAutoFetching { get => field; private set => SetField(ref field, value); }
    public Repository? CurrentRepository { get => field; private set => SetField(ref field, value); }

    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Bound in XAML and raised by PropertyChanged, a binding finds neither on a static property.")]
    public string AutoFetchDescription => Settings.Current.AutoFetchInterval > 0
        ? $"Auto fetch every {Settings.Current.AutoFetchInterval} min"
        : "Auto fetch disabled";

    public async Task StartAsync()
    {
        await RefreshAsync()
            .ConfigureAwait(true);

        if (Settings.Current.AutoFetchInterval > 0)
            await AutoFetchAsync()
                .ConfigureAwait(true);
    }

    public void UpdateAutoFetch()
    {
        autoFetchTimer_.Stop();

        if (Settings.Current.AutoFetchInterval > 0)
        {
            autoFetchTimer_.Interval = TimeSpan.FromMinutes(Settings.Current.AutoFetchInterval);
            autoFetchTimer_.Start();
        }

        RaisePropertyChanged(nameof(AutoFetchDescription));
    }

    public void CancelAutoFetch()
    {
        autoFetchCts_?.Cancel();
    }

    public void RefreshOnActivation()
    {
        if (DateTime.Now - lastRefresh_ > ActivationRefreshInterval)
            RefreshAsync().Forget();
    }

    public async Task RefreshAsync()
    {
        if (isRefreshing_)
        {
            isRefreshPending_ = true;
            return;
        }

        isRefreshing_ = true;
        try
        {
            do
            {
                isRefreshPending_ = false;

                var repositories = Settings.Current.Repositories.Where(r => r.IsActiveRepository()).ToList();
                var statuses = new RepositoryStatus?[repositories.Count];

                await Parallel.ForAsync(0, repositories.Count, new ParallelOptions { MaxDegreeOfParallelism = MaxParallelStatusQueries },
                    async (i, token) => statuses[i] = await GetStatusAsync(repositories[i], token).ConfigureAwait(false))
                    .ConfigureAwait(true);

                for (int i = 0; i < repositories.Count; i++)
                {
                    repositories[i].Status = statuses[i];
                }

                if (!repositories.SequenceEqual(Repositories))
                {
                    Repositories.Clear();
                    foreach (var repository in repositories)
                        Repositories.Add(repository);
                }

                lastRefresh_ = DateTime.Now;
                UpdateSummary();
            }
            while (isRefreshPending_);
        }
        finally
        {
            isRefreshing_ = false;
        }
    }

    internal static async Task<RepositoryStatus?> GetStatusAsync(Repository repository, CancellationToken token)
    {
        try
        {
            return await repository.GetStatusAsync(token)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (GitProcess.IsGitFailure(ex) || ex is OperationCanceledException)
        {
            Debug.WriteLine($"Failed to get status of {repository.Path}: {ex.Message}");
            return null;
        }
    }

    private void UpdateSummary()
    {
        HasStatus = Repositories.Any(r => r.Status != null || r.FetchError != null);
        (Summary, NeedsAttention) = Summarize(Repositories);
    }

    /// <summary>
    /// The text of the status bar and whether it is a warning.
    /// </summary>
    internal static (string Summary, bool NeedsAttention) Summarize(IReadOnlyCollection<Repository> repositories)
    {
        var statuses = repositories.Select(r => r.Status).OfType<RepositoryStatus>().ToList();

        int behind = statuses.Sum(s => s.Behind);
        int behindRepositories = statuses.Count(s => s.Behind > 0);
        int changedRepositories = statuses.Count(s => s.HasChanges);
        int failedFetches = repositories.Count(r => r.FetchError != null);

        if (behind == 0 && changedRepositories == 0 && failedFetches == 0)
            return ("✓ Repositories up to date", false);

        var parts = new[]
        {
            failedFetches > 0 ? $"⚠ Fetch failed in {Plural(failedFetches, "repository", "repositories")}" : null,
            behind > 0 ? $"↓ {Plural(behind, "commit")} to pull in {Plural(behindRepositories, "repository", "repositories")}" : null,
            changedRepositories > 0 ? $"● {changedRepositories} with uncommitted changes" : null
        };
        return (string.Join("   ", parts.OfType<string>()), true);
    }

    private async void AutoFetchTimer_Tick(object? sender, EventArgs e)
    {
        try
        {
            await AutoFetchAsync()
                .ConfigureAwait(true);
        }
        // FetchAllAsync keeps the error of each repository; anything else is a bug, shown by the application
        catch (Exception ex) when (GitProcess.IsGitFailure(ex))
        {
            Debug.WriteLine($"Auto fetch failed: {ex.Message}");
        }
    }

    private async Task AutoFetchAsync()
    {
        if (IsAutoFetching || !canAutoFetch_())
            return;

        using var cts = new CancellationTokenSource();
        autoFetchCts_ = cts;
        IsAutoFetching = true;
        try
        {
            await Settings.Current.Repositories.FetchAllAsync(r => CurrentRepository = r, cts.Token, interactive: false, AutoFetchTimeout)
                .ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            autoFetchCts_ = null;
            IsAutoFetching = false;
            CurrentRepository = null;
        }

        await RefreshAsync()
            .ConfigureAwait(true);
    }
}
