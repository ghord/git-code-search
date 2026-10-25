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
        if (!File.Exists(SettingsFilePath))
        {
            Settings.Current = new Settings();
            return;
        }

        try
        {
            using var stream = File.OpenRead(SettingsFilePath);
            Settings.Current = JsonSerializer.Deserialize<Settings>(stream) ?? new Settings();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error loading settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Settings.Current = new Settings();
        }
    }

    public static void SaveSettings()
    {
        try
        {
            string tempFilePath = SettingsFilePath + ".tmp";

            using (var stream = File.Create(tempFilePath))
            {
                JsonSerializer.Serialize(stream, Settings.Current);
            }

            SwapFiles(tempFilePath, SettingsFilePath);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error saving settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void SwapFiles(string sourceFilePath, string destinationFilePath)
    {
        FileInfo fileInfo = new(sourceFilePath);

        if (fileInfo.Exists && fileInfo.Length > 0)
        {
            File.Move(sourceFilePath, destinationFilePath, true);
            File.Delete(sourceFilePath);
        }
    }
}
