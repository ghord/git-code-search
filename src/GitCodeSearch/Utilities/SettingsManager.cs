using GitCodeSearch.Model;
using System;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace GitCodeSearch.Utilities;

internal static class SettingsManager
{
    public static readonly string SettingsFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gitcodesearch");

    public static void LoadSettings()
    {
        Settings.Current = Load(SettingsFilePath, out string? error);

        if (error != null)
            MessageBox.Show(error, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    /// <summary>
    /// Reads the settings, the defaults when there are none. A file which cannot be read is copied aside first:
    /// the defaults are saved over it when the application closes, and the copy keeps what the user can still repair.
    /// </summary>
    /// <param name="error">The message to show when the file could not be read, otherwise null.</param>
    internal static Settings Load(string path, out string? error)
    {
        error = null;

        if (!File.Exists(path))
            return new Settings();

        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<Settings>(stream) ?? new Settings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            string? backup = TryBackup(path);
            error = backup == null
                ? $"Error loading settings: {ex.Message}\n\nThe default settings are used."
                : $"Error loading settings: {ex.Message}\n\nThe default settings are used, the file was copied to {backup}.";
            return new Settings();
        }
    }

    private static string? TryBackup(string path)
    {
        try
        {
            string backup = $"{path}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}";
            File.Copy(path, backup, overwrite: true);
            return backup;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void SaveSettings()
    {
        try
        {
            Save(SettingsFilePath, Settings.Current);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            MessageBox.Show($"Error saving settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Writes a temporary file and moves it over the settings, so a failed write does not leave them half written.
    /// </summary>
    internal static void Save(string path, Settings settings)
    {
        string tempFilePath = path + ".tmp";

        using (var stream = File.Create(tempFilePath))
        {
            JsonSerializer.Serialize(stream, settings);
        }

        if (new FileInfo(tempFilePath).Length > 0)
            File.Move(tempFilePath, path, overwrite: true);
        else
            File.Delete(tempFilePath);
    }
}
