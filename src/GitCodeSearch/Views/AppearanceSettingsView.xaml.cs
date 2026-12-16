using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace GitCodeSearch.Views
{
    /// <summary>
    /// Interaction logic for AppearanceSettingsView.xaml
    /// </summary>
    internal partial class AppearanceSettingsView : UserControl
    {
        public AppearanceSettingsView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Closes the palette and lets the Windows color dialog pick the color, starting from the current one.
        /// </summary>
        private void MoreColors_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { DataContext: FileColorViewModel fileColor })
                return;

            // the dialog is modal, the palette popup would stay above it
            PresetColor_Click(sender, e);

            var initial = FileColors.TryParseColor(fileColor.Color, out var color) ? color : Colors.Gray;
            if (ColorDialog.Show(Window.GetWindow(this), initial) is Color picked)
                fileColor.Color = ColorDialog.ToHex(picked);
        }

        /// <summary>
        /// Lets the Windows color dialog pick the accent color, starting from the current one.
        /// </summary>
        private void CustomAccent_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SettingsViewModel settings)
                return;

            var initial = ThemeManager.TryGetAccentColor(settings.AccentColor, out var color) ? color : Color.FromRgb(0x00, 0x66, 0xCF);
            if (ColorDialog.Show(Window.GetWindow(this), initial) is Color picked)
                settings.AccentColor = ColorDialog.ToHex(picked);
        }

        /// <summary>
        /// A picked preset color closes the palette, the command has already set it.
        /// </summary>
        private void PresetColor_Click(object sender, RoutedEventArgs e)
        {
            for (DependencyObject? element = sender as DependencyObject; element != null;
                 element = LogicalTreeHelper.GetParent(element) ?? VisualTreeHelper.GetParent(element))
            {
                if (element is Popup popup)
                {
                    popup.IsOpen = false;
                    return;
                }
            }
        }
    }
}
