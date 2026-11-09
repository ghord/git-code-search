using GitCodeSearch.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;

namespace GitCodeSearch.Views
{
    /// <summary>
    /// Interaction logic for SettingsView.xaml
    /// </summary>
    public partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
            Loaded += SettingsView_Loaded;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            Window.GetWindow(this).DialogResult = true;
        }

        /// <summary>
        /// A running fetch keeps ShowDialog from returning (commands run in a nested dispatcher frame),
        /// so it is cancelled when the window closes and not after ShowDialog.
        /// </summary>
        private void SettingsView_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= SettingsView_Loaded;

            if (Window.GetWindow(this) is Window window)
                window.Closed += Window_Closed;
        }

        private void Window_Closed(object? sender, EventArgs e)
        {
            (DataContext as SettingsViewModel)?.CancelStatus();
        }
    }
}
