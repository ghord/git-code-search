using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Model;

public class Repositories : List<Repository>
{
    public async Task<HashSet<string>> GetAllBranchesAsync()
    {
        TryCreateInvalidBranchRegex(Settings.Current.InvalidBranchRegex, out var invalidBranchNameRegex, out _);

        var branches = await GetAllBranchNamesAsync();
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

            await foreach (var branch in repository.GetBranchesAsync())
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

    public async Task FetchAllAsync(Action<Repository?> action, CancellationToken cancellationToken, bool interactive = true)
    {
        action(null);

        foreach (var repository in this)
        {
            action(repository);

            if (!repository.IsActiveRepository())
                continue;

            await repository.FetchAsync(cancellationToken, interactive);

            if (cancellationToken.IsCancellationRequested)
                break;
        }

        action(null);
    }
}
