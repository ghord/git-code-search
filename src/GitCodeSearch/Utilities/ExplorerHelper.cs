using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace GitCodeSearch.Utilities;

public static class ExplorerHelper
{
    [DllImport("shell32.dll", SetLastError = true)]
    public static extern int SHOpenFolderAndSelectItems(nint pidlFolder, uint cidl, [In, MarshalAs(UnmanagedType.LPArray)] nint[] apidl, uint dwFlags);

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

        SHOpenFolderAndSelectItems(nativeFolder, (uint)fileArray.Length, fileArray, 0);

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
        catch (Exception e)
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

            // the cursor command of a custom installation
            using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "cursor", folderPath]) { CreateNoWindow = true, UseShellExecute = false });

            if (process == null)
                return false;

            process.WaitForExit(10_000);
            return !process.HasExited || process.ExitCode == 0;
        }
        catch (Exception e)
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
            using var _ = Process.Start(File.Exists(alias) ? alias : "wt.exe", ["-d", folderPath.Replace(";", "\\;")]);
            return true;
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
            return false;
        }
    }

    private static string? FindCursorExecutable()
    {
        string[] candidates =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "cursor", "Cursor.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "cursor", "Cursor.exe"),
        ];

        return Array.Find(candidates, File.Exists);
    }

    public static void OpenUrlInDefaultBrowser(string url)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo { UseShellExecute = true, FileName = url });
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
    }
}
