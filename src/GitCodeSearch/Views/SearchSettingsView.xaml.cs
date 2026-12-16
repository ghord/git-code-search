using GitCodeSearch.ViewModels;
using System.Windows.Controls;
using System.Windows.Input;

namespace GitCodeSearch.Views;

/// <summary>
/// Interaction logic for SearchSettingsView.xaml
/// </summary>
internal partial class SearchSettingsView : UserControl
{
    public SearchSettingsView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// The keys pressed in the box become the shortcut; Tab still moves on and Esc still cancels the settings,
    /// so the box can be left with the keyboard.
    /// </summary>
    private void GlobalHotKeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Alt with a key comes as Key.System
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;

        if (key == Key.Tab && (modifiers & ~ModifierKeys.Shift) == ModifierKeys.None)
            return;
        if (key == Key.Escape && modifiers == ModifierKeys.None)
            return;

        if (DataContext is SettingsViewModel viewModel)
            viewModel.RecordGlobalHotKey(modifiers, key);

        e.Handled = true;
    }
}
