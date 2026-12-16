using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GitCodeSearch.Model;

/// <summary>
/// Finds the git repositories in a folder and its subfolders, e.g. all the repositories of a work folder.
/// </summary>
internal static class RepositoryFinder
{
    /// <summary>
    /// A folder the user cannot open (e.g. "System Volume Information" of a drive) is left out instead of ending the search.
    /// A link to a folder (junction or symbolic link) is added when it is a repository, but not searched: a junction
    /// such as "Application Data" in the user profile points back to its parent, which would never end.
    /// The repositories are not searched for repositories in them, and neither are the packages in node_modules.
    /// </summary>
    public static List<string> Find(string root)
    {
        List<string> repositories = [];
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            // hidden folders are searched too, the default would skip them
            AttributesToSkip = FileAttributes.System
        };

        // a folder and whether it is a link; the listing of the parent gives its attributes, they are not read again
        var folders = new Stack<(string Path, bool IsLink)>();
        folders.Push((root, false));

        while (folders.TryPop(out var folder))
        {
            if (Repository.IsGitRepository(folder.Path))
            {
                repositories.Add(folder.Path);
                continue;
            }

            if (folder.IsLink || folder.Path != root && string.Equals(Path.GetFileName(folder.Path), "node_modules", StringComparison.OrdinalIgnoreCase))
                continue;

            DirectoryInfo[] subfolders;
            try
            {
                subfolders = new DirectoryInfo(folder.Path).GetDirectories("*", options);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            // pushed in reverse, so the repositories come in the order of the folders
            foreach (var subfolder in subfolders.OrderByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase))
                folders.Push((subfolder.FullName, subfolder.Attributes.HasFlag(FileAttributes.ReparsePoint)));
        }

        return repositories;
    }
}
