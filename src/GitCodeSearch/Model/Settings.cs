using GitCodeSearch.Utilities;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using System.Windows.Forms;

namespace GitCodeSearch.Model;

internal enum SearchType
{
    FileContent = 0,
    CommitMessage = 1,
    CodeHistory = 2
}

internal enum AppTheme
{
    Light = 0,
    Dark = 1,
    System = 2
}

internal record WindowPlacement(double Left, double Top, double Width, double Height, bool IsMaximized);

internal class Settings
{
    [JsonPropertyName("GitRepositores")]
    public Repositories Repositories { get; set; } = [];

    [JsonInclude]
    public Branch Branch = Branch.Empty;

    [JsonIgnore]
    public string Pattern = "*";

    [JsonIgnore]
    public SearchType SearchType;

    [StringSyntax("Regex")]
    public const string DefaultInvalidBranchRegex = @"(.*\/cherry-pick-\w*)|(.*\/revert-\w*)|(.*\/.*-patch-\d*)|(.*\/TFS-\d+.*)";

    /// <summary>
    /// Gets or sets the regular expression for invalid branch names, which are left out of the branch list.
    /// </summary>
    [StringSyntax("Regex")]
    public string InvalidBranchRegex { get; set; } = DefaultInvalidBranchRegex;

    /// <summary>
    /// Size of the settings window, null before it is first resized.
    /// </summary>
    public WindowPlacement? SettingsWindow { get; set; }

    /// <summary>
    /// Colors of the file names in the search results by extension.
    /// </summary>
    public List<FileColor> FileColors { get; set; } = FileColor.Defaults();

    public string OtherFilesColor { get; set; } = FileColor.DefaultOtherFilesColor;

    [JsonInclude]
    public bool IsCaseSensitive;

    [JsonInclude]
    public bool IsRegex;

    /// <summary>
    /// Only file content search supports whole words (git grep --word-regexp), git log has no such option.
    /// </summary>
    [JsonInclude]
    public bool IsWholeWord;

    public bool ShowInactiveRepositoriesInSearchResult { get; set; } = true;

    public bool WarnOnMissingBranch { get; set; } = true;

    public string PreviewTheme { get; set; } = "auto";

    public AppTheme Theme { get; set; }

    /// <summary>
    /// Color of the primary buttons, check boxes, switches and the selected tab: "#RRGGBB",
    /// <see cref="ThemeManager.SystemAccent"/> for the Windows accent color, or empty for the blue of the theme.
    /// </summary>
    public string AccentColor { get; set; } = string.Empty;

    public SearchHistory SearchHistory { get; set; } = [];

    /// <summary>
    /// The entries of the command palette used most recently, the latest first, which it shows first.
    /// </summary>
    public List<string> RecentPaletteCommands { get; set; } = [];

    /// <summary>
    /// Whether <see cref="GlobalHotKey"/> brings up the window from any application.
    /// </summary>
    public bool GlobalHotKeyEnabled { get; set; } = true;

    /// <summary>
    /// The shortcut for the whole system, e.g. "Ctrl+Alt+F", see <see cref="HotKey"/>.
    /// </summary>
    public string GlobalHotKey { get; set; } = HotKey.Default;

    /// <summary>
    /// Whether the global shortcut puts the text of the clipboard into the search box.
    /// </summary>
    public bool PasteClipboardOnHotKey { get; set; } = true;

    /// <summary>
    /// Whether the global shortcut also starts the search of the text of the clipboard.
    /// </summary>
    public bool SearchOnHotKey { get; set; }

    /// <summary>
    /// Whether closing the window keeps the application running in the notification area, where the global shortcut still works.
    /// </summary>
    public bool RunInBackground { get; set; } = true;

    /// <summary>
    /// Whether the application starts with Windows, in the notification area; see <see cref="StartupRegistration"/>.
    /// </summary>
    public bool StartWithWindows { get; set; }

    /// <summary>
    /// Whether the notification that the closed window keeps the application running was shown; it is shown once.
    /// </summary>
    public bool StillRunningShown { get; set; }

    public bool UseTabs { get; set; } = true;

    public bool GroupResults { get; set; } = true;

    [JsonInclude]
    public bool ShowPreview = true;

    /// <summary>
    /// Width of the preview pane next to the results, in device independent pixels.
    /// </summary>
    public double PreviewWidth { get; set; } = 520;

    /// <summary>
    /// Bounds of the main window when it was closed, null before the first run.
    /// </summary>
    public WindowPlacement? MainWindow { get; set; }

    /// <summary>
    /// Interval of the automatic fetch of all repositories in minutes, 0 disables it.
    /// </summary>
    public int AutoFetchInterval { get; set; }

    public List<Branch> FavouriteBranches { get; set; } = [];

    public static Settings Current { get; set; } = new Settings();
}
