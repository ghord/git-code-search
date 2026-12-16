using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Model;

internal class Repositories : List<Repository>
{
    public async Task<HashSet<string>> GetAllBranchesAsync()
    {
        TryCreateInvalidBranchRegex(Settings.Current.InvalidBranchRegex, out var invalidBranchNameRegex, out _);

        var branches = await GetAllBranchNamesAsync()
            .ConfigureAwait(false);
        if (invalidBranchNameRegex != null)
            branches.RemoveWhere(invalidBranchNameRegex.IsMatch);

        return branches;
    }

    /// <summary>
    /// Branches of the active repositories, including the ones the invalid branch regex leaves out.
    /// </summary>
    public async Task<HashSet<string>> GetAllBranchNamesAsync()
    {
        HashSet<string> branches = [];

        foreach (var repository in this)
        {
            if (!repository.IsActiveRepository())
                continue;

            await foreach (var branch in repository.GetBranchesAsync()
                .ConfigureAwait(false))
                branches.Add(branch);
        }

        return branches;
    }

    /// <summary>
    /// An empty pattern hides no branch and is valid; an invalid one gives the parser message as <paramref name="error"/>.
    /// </summary>
    public static bool TryCreateInvalidBranchRegex(string? pattern, out Regex? regex, out string? error)
    {
        regex = null;
        error = null;

        if (string.IsNullOrEmpty(pattern))
            return true;

        try
        {
            regex = new Regex(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(100));
            return true;
        }
        catch (ArgumentException ex)
        {
            Debug.WriteLine($"TryCreateInvalidBranchRegex: {ex.Message}");
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Fetches the active repositories one by one; why a fetch failed is kept in <see cref="Repository.FetchError"/>.
    /// </summary>
    /// <param name="timeout">How long a fetch of one repository may take, e.g. one waiting for an answer nobody gives; null for no limit.
    /// A fetch which takes longer fails, and the next repository is fetched.</param>
    public async Task FetchAllAsync(Action<Repository?> action, CancellationToken cancellationToken, bool interactive = true, TimeSpan? timeout = null)
    {
        action(null);

        // the settings may replace the list while the fetch runs
        foreach (var repository in this.ToList())
        {
            action(repository);

            if (!repository.IsActiveRepository())
                continue;

            using var repositoryCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (timeout != null)
                repositoryCts.CancelAfter(timeout.Value);

            try
            {
                // the next call of action updates the UI (the progress of the fetch)
                repository.FetchError = await repository.FetchAsync(repositoryCts.Token, interactive)
                    .ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // only the timeout cancels the fetch of one repository
                repository.FetchError = $"The fetch took longer than {FormatTimeout(timeout!.Value)} and was stopped.";
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                repository.FetchError = ex.Message;
            }

            if (cancellationToken.IsCancellationRequested)
                break;
        }

        action(null);
    }

    private static string FormatTimeout(TimeSpan timeout) =>
        timeout.TotalMinutes >= 1 ? $"{timeout.TotalMinutes:0.#} min" : $"{timeout.TotalSeconds:0.#} s";
}
