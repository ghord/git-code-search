using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace GitCodeSearch.Utilities;

internal static class ExplorerHelper
{
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("shell32.dll", SetLastError = true)]
    public static extern int SHOpenFolderAndSelectItems(nint pidlFolder, uint cidl, [In, MarshalAs(UnmanagedType.LPArray)] nint[] apidl, uint dwFlags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("shell32.dll", SetLastError = true)]
    public static extern void SHParseDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, nint bindingContext, [Out] out nint pidl, uint sfgaoIn, [Out] out uint psfgaoOut);

    public static void OpenFolderAndSelectItem(string folderPath, string file)
    {
        SHParseDisplayName(folderPath, nint.Zero, out nint nativeFolder, 0, out _);

        if (nativeFolder == nint.Zero)
        {
            // Log error, can't find folder
            return;
        }

        SHParseDisplayName(Path.Combine(folderPath, file), nint.Zero, out nint nativeFile, 0, out _);

        nint[] fileArray;
        if (nativeFile == nint.Zero)
        {
            // Open the folder without the file selected if we can't find the file
            fileArray = [];
        }
        else
        {
            fileArray = [nativeFile];
        }

        int result = SHOpenFolderAndSelectItems(nativeFolder, (uint)fileArray.Length, fileArray, 0);
        if (result < 0)
            Debug.WriteLine($"Failed to open {folderPath} in Explorer: 0x{result:X8}");

        Marshal.FreeCoTaskMem(nativeFolder);
        if (nativeFile != nint.Zero)
        {
            Marshal.FreeCoTaskMem(nativeFile);
        }
    }

    public static void OpenFileInDefaultProgram(string filePath)
    {
        try
        {
            using Process explorerProcess = new();
            explorerProcess.StartInfo.FileName = "explorer";
            explorerProcess.StartInfo.Arguments = $"\"{filePath.Replace('/', '\\')}\"";
            explorerProcess.Start();
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            Debug.WriteLine(e);
        }
    }

    /// <summary>
    /// Opens the folder in Cursor; returns false if Cursor is not installed.
    /// </summary>
    public static bool OpenFolderInCursor(string folderPath)
    {
        try
        {
            if (FindCursorExecutable() is string cursor)
            {
                using var _ = Process.Start(cursor, [folderPath]);
                return true;
            }

            // the cursor command of an installation whose Cursor.exe is not found, run by cmd
            if (GetCmdArguments("cursor", folderPath) is not string arguments)
                return false;

            using var process = Process.Start(new ProcessStartInfo("cmd.exe", arguments) { CreateNoWindow = true, UseShellExecute = false });

            if (process == null)
                return false;

            process.WaitForExit(10_000);
            return !process.HasExited || process.ExitCode == 0;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            Debug.WriteLine(e);
            return false;
        }
    }

    /// <summary>
    /// Opens Windows Terminal in the folder; returns false if Windows Terminal is not installed.
    /// </summary>
    public static bool OpenFolderInWindowsTerminal(string folderPath)
    {
        string alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "wt.exe");

        try
        {
            // wt treats ';' as a command separator
            using var _ = Process.Start(File.Exists(alias) ? alias : "wt.exe", ["-d", folderPath.Replace(";", "\\;", StringComparison.Ordinal)]);
            return true;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            Debug.WriteLine(e);
            return false;
        }
    }

    /// <summary>
    /// The command line of cmd.exe running <paramref name="command"/> for the folder; null for a folder cmd cannot be given safely.
    /// The folder is quoted, so '&amp;', '|', '^' or '(' in its name do not start another command. cmd expands
    /// %variables% even within quotes, and a quote cannot be escaped at all, so such a folder is not passed.
    /// The quote is not the first character after /c, so cmd keeps it.
    /// </summary>
    internal static string? GetCmdArguments(string command, string folderPath)
    {
        if (folderPath.Contains('%', StringComparison.Ordinal) || folderPath.Contains('"', StringComparison.Ordinal))
            return null;

        return $"/d /c {command} \"{folderPath}\"";
    }

    private static string? FindCursorExecutable()
    {
        string[] candidates =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "cursor", "Cursor.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "cursor", "Cursor.exe"),
            .. FindCursorExecutablesInPath(),
        ];

        return Array.Find(candidates, File.Exists);
    }

    /// <summary>
    /// The installer puts "resources\app\bin" of the installation into PATH; Cursor.exe is three folders up.
    /// </summary>
    private static string[] FindCursorExecutablesInPath()
    {
        string[] directories = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return [.. directories
            .Where(directory => File.Exists(Path.Combine(directory, "cursor.cmd")))
            .Select(directory => GetFullPathOrNull(Path.Combine(directory, "..", "..", "..", "Cursor.exe")))
            .OfType<string>()];
    }

    private static string? GetFullPathOrNull(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    public static void OpenUrlInDefaultBrowser(string url)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo { UseShellExecute = true, FileName = url });
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            Debug.WriteLine(e);
        }
    }
}
