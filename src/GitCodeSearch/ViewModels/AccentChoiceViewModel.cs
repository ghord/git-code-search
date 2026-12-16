using System.Windows.Media;

namespace GitCodeSearch.ViewModels;

/// <summary>
/// One accent color offered in the settings.
/// </summary>
/// <param name="value">The <see cref="Model.Settings.AccentColor"/> it sets.</param>
internal class AccentChoiceViewModel(string name, string value, Color color) : ViewModelBase
{
    public string Name { get; } = name;

    public string Value { get; } = value;

    public Brush Brush
    {
        get => field;
        private set => SetField(ref field, value);
    } = CreateBrush(color);

    public bool IsSelected
    {
        get => field;
        set => SetField(ref field, value);
    }

    /// <summary>
    /// The custom choice shows the color picked last.
    /// </summary>
    public void SetColor(Color color) => Brush = CreateBrush(color);

    private static SolidColorBrush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
