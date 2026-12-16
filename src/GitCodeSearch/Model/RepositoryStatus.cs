using System;
using System.Collections.Generic;
using System.Linq;

namespace GitCodeSearch.Model;

internal record RepositoryStatus(string Branch, string? Upstream, int Ahead, int Behind, int Changes, int Untracked, DateTime? LastFetch)
{
    public bool HasChanges => Changes > 0 || Untracked > 0;

    public string Badge => string.Join(" ", new[]
    {
        Behind > 0 ? $"↓{Behind}" : null,
        Ahead > 0 ? $"↑{Ahead}" : null,
        HasChanges ? $"●{Changes + Untracked}" : null
    }.OfType<string>());

    public string Description
    {
        get
        {
            List<string> lines = [Upstream == null ? $"Branch: {Branch} (no upstream)" : $"Branch: {Branch} → {Upstream}"];

            if (Upstream != null)
                lines.Add(Behind == 0 && Ahead == 0 ? "Up to date with upstream" : $"{Behind} commit(s) to pull, {Ahead} to push");

            lines.Add(HasChanges ? $"{Changes} changed file(s), {Untracked} untracked" : "No uncommitted changes");
            lines.Add(LastFetch == null ? "Never fetched" : $"Last fetch: {LastFetch:g}");

            return string.Join(Environment.NewLine, lines);
        }
    }

    /// <summary>
    /// Parses the output of <c>git status --porcelain=v2 --branch</c>.
    /// </summary>
    public static RepositoryStatus? Parse(IEnumerable<string> lines, DateTime? lastFetch)
    {
        string? branch = null;
        string? upstream = null;
        int ahead = 0, behind = 0, changes = 0, untracked = 0;

        foreach (var line in lines)
        {
            if (line.StartsWith("# branch.head ", StringComparison.Ordinal))
            {
                branch = line["# branch.head ".Length..];
            }
            else if (line.StartsWith("# branch.upstream ", StringComparison.Ordinal))
            {
                upstream = line["# branch.upstream ".Length..];
            }
            else if (line.StartsWith("# branch.ab ", StringComparison.Ordinal))
            {
                var parts = line["# branch.ab ".Length..].Split(' ');
                if (parts.Length == 2)
                {
                    // a count which is not a number is taken as none
                    ahead = int.TryParse(parts[0].TrimStart('+'), out int parsedAhead) ? parsedAhead : 0;
                    behind = int.TryParse(parts[1].TrimStart('-'), out int parsedBehind) ? parsedBehind : 0;
                }
            }
            else if (line.StartsWith("1 ", StringComparison.Ordinal) || line.StartsWith("2 ", StringComparison.Ordinal) || line.StartsWith("u ", StringComparison.Ordinal))
            {
                changes++;
            }
            else if (line.StartsWith("? ", StringComparison.Ordinal))
            {
                untracked++;
            }
        }

        return branch == null ? null : new RepositoryStatus(branch, upstream, ahead, behind, changes, untracked, lastFetch);
    }
}
