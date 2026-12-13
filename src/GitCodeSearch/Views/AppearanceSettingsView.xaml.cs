using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace GitCodeSearch.Views
{
    /// <summary>
    /// Interaction logic for AppearanceSettingsView.xaml
    /// </summary>
    public partial class AppearanceSettingsView : UserControl
    {
        public AppearanceSettingsView()
        {
            InitializeComponent();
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
