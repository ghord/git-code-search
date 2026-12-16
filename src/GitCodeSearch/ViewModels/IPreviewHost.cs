namespace GitCodeSearch.ViewModels;

/// <summary>
/// The preview pane of the main window, shared by all search tabs.
/// </summary>
internal interface IPreviewHost
{
    /// <summary>
    /// The file preview currently loaded in the pane, its content is reused when moving within the same file.
    /// </summary>
    PreviewViewModel? FilePreview { get; }

    bool IsPreviewVisible { get; }

    /// <summary>
    /// Shows a <see cref="PreviewViewModel"/>, a <see cref="DiffPreviewViewModel"/> or, for null, the empty pane.
    /// <paramref name="reveal"/> opens the pane when it is hidden.
    /// </summary>
    void ShowPreview(ViewModelBase? preview, bool reveal);
}
