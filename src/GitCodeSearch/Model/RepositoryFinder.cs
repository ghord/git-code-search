using System;
using System.Collections.Generic;
using System.IO;

namespace GitCodeSearch.Model;

/// <summary>
/// Finds the git repositories in a folder and its subfolders, e.g. all the repositories of a work folder.
/// </summary>
public static class RepositoryFinder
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

        var folders = new Stack<string>();
        folders.Push(root);

        while (folders.Count > 0)
        {
            string folder = folders.Pop();

            if (Repository.IsGitRepository(folder))
            {
                repositories.Add(folder);
                continue;
            }

            if (folder != root && (IsLink(folder) || string.Equals(Path.GetFileName(folder), "node_modules", StringComparison.OrdinalIgnoreCase)))
                continue;

            IEnumerable<string> subfolders;
            try
            {
                subfolders = Directory.GetDirectories(folder, "*", options);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            // pushed in reverse, so the repositories come in the order of the folders
            foreach (string subfolder in Reverse(subfolders))
                folders.Push(subfolder);
        }

        return repositories;
    }

    private static bool IsLink(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).Attributes.HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static IEnumerable<string> Reverse(IEnumerable<string> items)
    {
        var list = new List<string>(items);
        list.Sort(StringComparer.OrdinalIgnoreCase);
        list.Reverse();
        return list;
    }
}
