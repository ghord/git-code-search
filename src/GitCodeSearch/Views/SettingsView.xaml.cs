using GitCodeSearch.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GitCodeSearch.Views
{
    /// <summary>
    /// Interaction logic for SettingsView.xaml
    /// </summary>
    internal partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
            Loaded += SettingsView_Loaded;
        }

        private void OkButton_Click(object sender, RoutedEventArgs e) => Accept();

        private void SettingsView_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
            {
                Accept();
                e.Handled = true;
            }
        }

        private void Accept()
        {
            if (DataContext is SettingsViewModel { CanApply: true })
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
