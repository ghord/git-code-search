using System;
using System.Windows;
using System.Windows.Controls;

namespace GitCodeSearch.ViewModels;

internal static class DialogHelper
{
    /// <param name="closing">Called with the window when it closes, e.g. to remember its size.</param>
    public static bool ShowDialog(UserControl view, string title, double width = 800, double height = 600,
        double minWidth = 0, double minHeight = 0, Action<Window>? closing = null)
    {
        var dialogWindow = new Window
        {
            Owner = Application.Current.MainWindow,
            Content = view,
            Title = title,
            Width = Math.Max(width, minWidth),
            Height = Math.Max(height, minHeight),
            MinWidth = minWidth,
            MinHeight = minHeight,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        if (closing != null)
            dialogWindow.Closing += (s, e) => closing(dialogWindow);

        return dialogWindow.ShowDialog() == true;
    }
}
