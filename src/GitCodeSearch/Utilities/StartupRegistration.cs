using Microsoft.Win32;
using System;
using System.IO;
using System.Security;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Starts the application with Windows: a value in the Run key of the current user, which starts it in the notification area.
/// </summary>
internal static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "GitCodeSearch";

    /// <summary>
    /// The argument which starts the application with its window hidden, in the notification area.
    /// </summary>
    public const string BackgroundArgument = "--background";

    /// <summary>
    /// Adds or removes the value; written again at every start, so a moved application still starts.
    /// </summary>
    /// <returns>An error message, or null when it succeeded.</returns>
    public static string? Update(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled && Environment.ProcessPath is { } path)
                key.SetValue(ValueName, CommandLine(path));
            else if (key.GetValue(ValueName) != null)
                key.DeleteValue(ValueName, throwOnMissingValue: false);

            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            return $"Starting with Windows could not be changed: {e.Message}";
        }
    }

    internal static string CommandLine(string path) => $"\"{path}\" {BackgroundArgument}";
}
