using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using System;
using System.Linq;
using System.Windows.Media;

namespace GitCodeSearch.ViewModels;

/// <summary>
/// One row of the file colors in the settings: the color, the extensions and a sample of a colored file name.
/// </summary>
internal class FileColorViewModel : ViewModelBase
{
    private readonly Action onChanged_;

    public FileColorViewModel(string extensions, string color, Action onChanged)
    {
        onChanged_ = onChanged;
        Extensions = extensions;
        Color = color;
        PickColorCommand = new RelayCommand<string>(picked => Color = picked);
    }

    public string Extensions
    {
        get => field;
        set
        {
            SetField(ref field, value);
            RaisePropertyChanged(nameof(Sample));
            onChanged_();
        }
    } = string.Empty;

    public string Color
    {
        get => field;
        set
        {
            SetField(ref field, value);
            IsValid = FileColors.TryParseColor(value, out var color);
            Brush = IsValid ? new SolidColorBrush(color) : Brushes.Transparent;
            RaisePropertyChanged(nameof(IsValid));
            RaisePropertyChanged(nameof(Brush));
            RaisePropertyChanged(nameof(SampleBrush));
            onChanged_();
        }
    } = string.Empty;

    public bool IsValid { get; private set; }

    /// <summary>
    /// The color as it is set, for the swatch.
    /// </summary>
    public Brush Brush { get; private set; } = Brushes.Transparent;

    /// <summary>
    /// The color as the results show it in the theme shown, made readable on its background, see <see cref="FileColors.Readable(Color)"/>.
    /// </summary>
    public Brush SampleBrush => Brush is SolidColorBrush brush ? new SolidColorBrush(FileColors.Readable(brush.Color)) : Brushes.Transparent;

    /// <summary>
    /// The theme was switched, <see cref="SampleBrush"/> depends on its background.
    /// </summary>
    public void RefreshSample() => RaisePropertyChanged(nameof(SampleBrush));

    /// <summary>
    /// A file name with the first extension, shown in the color to judge it against the theme.
    /// </summary>
    public string Sample => FileColors.ParseExtensions(Extensions).FirstOrDefault() is string extension ? "File" + extension : "File";

    /// <summary>
    /// Sets one of the <see cref="SettingsViewModel.PresetColors"/>.
    /// </summary>
    public RelayCommand<string> PickColorCommand { get; }

    public FileColor ToModel() => new(Extensions.Trim(), Color.Trim());

    /// <summary>
    /// Same extensions and color as <paramref name="fileColor"/>, however they are written.
    /// </summary>
    public bool Matches(FileColor fileColor) =>
        FileColors.ParseExtensions(Extensions).SequenceEqual(FileColors.ParseExtensions(fileColor.Extensions))
        && SameColor(Color, fileColor.Color);

    public static bool SameColor(string a, string b) =>
        FileColors.TryParseColor(a, out var first) && FileColors.TryParseColor(b, out var second) && first == second;
}
