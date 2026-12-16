using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using GitCodeSearch.Views;
using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace GitCodeSearch;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "A window is not disposed; its Closed handler disposes the icon of the notification area.")]
internal partial class MainWindow : Window
{
    private MainViewModel ViewModel
    {
        get;
        set
        {
            field = value;
            DataContext = value;
        }
    }

    public MainWindow()
    {
        InitializeComponent();
        ViewModel = new MainViewModel();
        Activated += (s, e) => ViewModel.RepositoryStatus.RefreshOnActivation();
        Closing += (s, e) => ViewModel.RepositoryStatus.CancelAutoFetch();

        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        UpdatePreviewColumn();

        RestorePlacement();
        Closing += (s, e) => SavePlacement();
        StateChanged += (s, e) => UpdateTitleBarForState();
        UpdateTitleBarForState();
    }

    #region Own title bar

    private const int WM_NCHITTEST = 0x0084;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int WM_NCLBUTTONUP = 0x00A2;
    private const int WM_NCMOUSELEAVE = 0x02A2;
    private const int HTMAXBUTTON = 9;
    private const int SM_CXSIZEFRAME = 32;
    private const int SM_CXPADDEDBORDER = 92;

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void MinimizeWindow_Executed(object sender, ExecutedRoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    private void MaximizeWindow_Executed(object sender, ExecutedRoutedEventArgs e) => SystemCommands.MaximizeWindow(this);
    private void RestoreWindow_Executed(object sender, ExecutedRoutedEventArgs e) => SystemCommands.RestoreWindow(this);
    private void CloseWindow_Executed(object sender, ExecutedRoutedEventArgs e) => SystemCommands.CloseWindow(this);

    /// <summary>
    /// A maximized window with a custom chrome reaches past the screen by the width of its resize frame,
    /// which would cut the title bar and the window buttons.
    /// </summary>
    private void UpdateTitleBarForState()
    {
        bool maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
        RestoreButton.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;

        double frame = 0;
        if (maximized)
        {
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            frame = (GetSystemMetrics(SM_CXSIZEFRAME) + GetSystemMetrics(SM_CXPADDEDBORDER)) / scale;
        }
        RootGrid.Margin = new Thickness(frame);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(TitleBarHook);

        globalHotKey_ = new GlobalHotKeyRegistration(handle);
        HwndSource.FromHwnd(handle)?.AddHook(GlobalHotKeyHook);
        UpdateGlobalHotKey();
        UpdateBackground();
        ViewModel.SettingsApplied += () =>
        {
            UpdateGlobalHotKey();
            UpdateBackground();
        };
        Closed += (s, e) =>
        {
            globalHotKey_.Unregister();
            trayIcon_?.Dispose();
            trayIcon_ = null;
        };

        // Windows 11 rounds the corners of the window frame; Windows 10 has no such attribute and fails, the corners stay square
        int corner = DWMWCP_ROUND;
        _ = DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
    }

    /// <summary>
    /// Windows 11 shows the snap layouts when the maximize button answers HTMAXBUTTON to the hit test,
    /// so the button is hit tested here; the mouse then no longer reaches it, so its hover and click are handled here too.
    /// </summary>
    private IntPtr TitleBarHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WM_NCHITTEST:
                bool over = IsOverMaximizeButton(lParam);
                SetCaptionButtonHover(over);
                if (over)
                {
                    handled = true;
                    return HTMAXBUTTON;
                }
                break;
            case WM_NCLBUTTONDOWN when wParam == HTMAXBUTTON:
                handled = true;
                break;
            case WM_NCLBUTTONUP when wParam == HTMAXBUTTON:
                handled = true;
                if (WindowState == WindowState.Maximized)
                    SystemCommands.RestoreWindow(this);
                else
                    SystemCommands.MaximizeWindow(this);
                break;
            case WM_NCMOUSELEAVE:
                SetCaptionButtonHover(false);
                break;
        }
        return IntPtr.Zero;
    }

    private Button VisibleMaximizeButton => WindowState == WindowState.Maximized ? RestoreButton : MaximizeButton;

    private bool IsOverMaximizeButton(IntPtr lParam)
    {
        var button = VisibleMaximizeButton;
        if (!button.IsVisible)
            return false;

        // screen coordinates in physical pixels, signed for monitors left of or above the primary one
        int x = unchecked((short)(long)lParam);
        int y = unchecked((short)((long)lParam >> 16));
        try
        {
            var topLeft = button.PointToScreen(new Point(0, 0));
            var bottomRight = button.PointToScreen(new Point(button.ActualWidth, button.ActualHeight));
            return x >= topLeft.X && x < bottomRight.X && y >= topLeft.Y && y < bottomRight.Y;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void SetCaptionButtonHover(bool hover)
    {
        var button = VisibleMaximizeButton;
        if (hover)
            button.SetResourceReference(BackgroundProperty, "PressedOverlayBrush");
        else
            button.ClearValue(BackgroundProperty);
    }

    #endregion

    /// <summary>
    /// The saved bounds are used only when they are still on a screen, a monitor may have been disconnected.
    /// </summary>
    private void RestorePlacement()
    {
        if (Settings.Current.MainWindow is not { } placement || placement.Width < 300 || placement.Height < 200)
            return;

        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var bounds = new Rect(placement.Left, placement.Top, placement.Width, placement.Height);
        if (!screen.IntersectsWith(bounds) || Rect.Intersect(screen, bounds).Width < 100)
            return;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = placement.Left;
        Top = placement.Top;
        Width = placement.Width;
        Height = placement.Height;
        if (placement.IsMaximized)
            WindowState = WindowState.Maximized;
    }

    private void SavePlacement()
    {
        // started in the background and never shown: the window has no size yet, the saved placement stays as it is
        if (!IsLoaded)
            return;

        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        if (!bounds.IsEmpty)
            Settings.Current.MainWindow = new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized);

        if (ViewModel.IsPreviewVisible && PreviewColumn.ActualWidth > 0)
            Settings.Current.PreviewWidth = PreviewColumn.ActualWidth;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsPreviewVisible))
            return;

        UpdatePreviewColumn();

        if (ViewModel.IsPreviewVisible)
            FindVisualChild<SearchView>(TabControl)?.RefreshPreview();
    }

    /// <summary>
    /// A hidden pane must not keep its width, the results then take the whole window.
    /// </summary>
    private void UpdatePreviewColumn()
    {
        PreviewColumn.MinWidth = ViewModel.IsPreviewVisible ? 200 : 0;
        PreviewColumn.Width = ViewModel.IsPreviewVisible
            ? new GridLength(Math.Max(200, Settings.Current.PreviewWidth))
            : new GridLength(0);
    }

    private void PreviewSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        Settings.Current.PreviewWidth = PreviewColumn.ActualWidth;
    }

    /// <summary>
    /// The headers are in one scrolled row, so a new or selected tab may be out of view.
    /// </summary>
    private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // selection changes of the result lists bubble up too
        if (e.OriginalSource != TabControl)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (TabControl.ItemContainerGenerator.ContainerFromItem(TabControl.SelectedItem) is TabItem tabItem)
                tabItem.BringIntoView();
        });
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;

        if (e.Key == Key.F && modifiers is (ModifierKeys.Control | ModifierKeys.Shift) or ModifierKeys.Control)
        {
            FocusSearchBox();
            e.Handled = true;
        }
        else if (e.Key == Key.F8 && modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            FindVisualChild<SearchView>(TabControl)?.SelectAdjacentResult(modifiers == ModifierKeys.Shift ? -1 : 1);
            e.Handled = true;
        }
    }

    /// <summary>
    /// The search box with its text selected, so typing replaces it.
    /// </summary>
    private void FocusSearchBox()
    {
        SearchBox.Focus();
        (SearchBox.Template.FindName("PART_EditableTextBox", SearchBox) as TextBox)?.SelectAll();
    }

    #region Global shortcut

    private GlobalHotKeyRegistration? globalHotKey_;

    private void UpdateGlobalHotKey() =>
        globalHotKey_?.Update(Settings.Current.GlobalHotKeyEnabled, Settings.Current.GlobalHotKey);

    private IntPtr GlobalHotKeyHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (GlobalHotKeyRegistration.IsHotKeyMessage(msg, wParam))
        {
            handled = true;
            BringUpFromHotKey();
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// Shows the window in front, also when it is minimized or behind other windows, with the text of the clipboard in the search box.
    /// Windows lets the application which received the shortcut take the foreground.
    /// </summary>
    private void BringUpFromHotKey()
    {
        if (!BringUp())
            return;

        ViewModel.OnGlobalHotKey(ReadClipboardText());
        FocusSearchBox();
    }

    /// <summary>
    /// Shows the window in front, also when it is minimized or hidden in the notification area.
    /// </summary>
    /// <returns>False when an open dialog (e.g. the settings) came up instead: it keeps the window disabled.</returns>
    internal bool BringUp()
    {
        if (WindowState == WindowState.Minimized)
            SystemCommands.RestoreWindow(this);

        Show();

        foreach (Window owned in OwnedWindows)
        {
            if (owned.IsVisible)
            {
                owned.Activate();
                return false;
            }
        }

        Activate();
        return true;
    }

    /// <summary>
    /// The text of the clipboard, null when it holds none or another application keeps it open.
    /// </summary>
    private static string? ReadClipboardText()
    {
        try
        {
            return Clipboard.ContainsText() ? Clipboard.GetText() : null;
        }
        catch (ExternalException)
        {
            return null;
        }
    }

    #endregion

    #region Running in the background

    private TrayIcon? trayIcon_;

    /// <summary>
    /// Set by Exit of the menu of the icon: closing the window then ends the application instead of hiding it.
    /// </summary>
    private bool exitRequested_;

    /// <summary>
    /// The icon in the notification area while the application runs in the background, and the start with Windows.
    /// </summary>
    private void UpdateBackground()
    {
        if (Settings.Current.RunInBackground && trayIcon_ == null)
            trayIcon_ = new TrayIcon(() => BringUp(), Exit);
        else if (!Settings.Current.RunInBackground && trayIcon_ != null)
        {
            trayIcon_.Dispose();
            trayIcon_ = null;
        }

        if (StartupRegistration.Update(Settings.Current.RunInBackground && Settings.Current.StartWithWindows) is { } error)
            MessageBox.Show(this, error, "Git Code Search", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>
    /// Started with Windows: the window is created, so the global shortcut works, but stays hidden in the notification area.
    /// </summary>
    internal void StartInBackground() => new WindowInteropHelper(this).EnsureHandle();

    private void Exit()
    {
        exitRequested_ = true;
        foreach (Window owned in OwnedWindows)
            owned.Close();
        Close();
    }

    /// <summary>
    /// Closing the window hides it while the application runs in the background; its handlers (saving the placement,
    /// stopping the automatic fetch) run only when it really closes, except the placement, which is kept for the next showing.
    /// </summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (exitRequested_ || trayIcon_ == null || !Settings.Current.RunInBackground)
        {
            base.OnClosing(e);
            return;
        }

        e.Cancel = true;
        SavePlacement();
        ViewModel.CommandPalette.Close();
        Hide();

        if (!Settings.Current.StillRunningShown)
        {
            Settings.Current.StillRunningShown = true;
            trayIcon_.ShowStillRunning(Settings.Current.GlobalHotKeyEnabled ? Settings.Current.GlobalHotKey : string.Empty);
        }

        // the application may run for days, until Windows ends it
        SettingsManager.SaveSettings();
    }

    #endregion

    #region Command palette

    /// <summary>
    /// Where the focus was before the palette opened, it goes back there unless the command moved it elsewhere.
    /// </summary>
    private IInputElement? focusBeforePalette_;

    private void CommandPalettePopup_Opened(object? sender, EventArgs e)
    {
        // in the middle of the window, its top edge (with the margin of the shadow) just below the title bar
        var content = (FrameworkElement)CommandPalettePopup.Child;
        double width = content.Width + content.Margin.Left + content.Margin.Right;
        CommandPalettePopup.HorizontalOffset = Math.Max(0, (RootGrid.ActualWidth - width) / 2);
        CommandPalettePopup.VerticalOffset = TitleBar.ActualHeight - content.Margin.Top / 2;

        focusBeforePalette_ = Keyboard.FocusedElement;
        CommandPaletteFilter.Focus();
        Keyboard.Focus(CommandPaletteFilter);
    }

    private void CommandPalettePopup_Closed(object? sender, EventArgs e)
    {
        // a command which opened a dialog or focused something else keeps its focus
        if (IsActive && (Keyboard.FocusedElement == null || Keyboard.FocusedElement == CommandPaletteFilter))
        {
            UIElement previous = focusBeforePalette_ as UIElement is { IsVisible: true } visible ? visible : SearchBox;
            previous.Focus();
        }

        focusBeforePalette_ = null;
    }

    private void CommandPaletteFilter_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var palette = ViewModel.CommandPalette;
        switch (e.Key)
        {
            case Key.Down:
                palette.MoveSelection(1);
                break;
            case Key.Up:
                palette.MoveSelection(-1);
                break;
            case Key.PageDown:
                palette.MoveSelection(10);
                break;
            case Key.PageUp:
                palette.MoveSelection(-10);
                break;
            case Key.Enter:
                palette.Execute();
                break;
            case Key.Escape:
                palette.Close();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void CommandPaletteList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CommandPaletteList.SelectedItem is { } selected)
            CommandPaletteList.ScrollIntoView(selected);
    }

    private void CommandPaletteList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(CommandPaletteList, source) is ListBoxItem { DataContext: PaletteCommand command })
        {
            ViewModel.CommandPalette.Execute(command);
            e.Handled = true;
        }
    }

    #endregion

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found)
                return found;
            if (FindVisualChild<T>(child) is T descendant)
                return descendant;
        }
        return null;
    }

    private void TabItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            CloseTabItem(sender);
        }
    }

    private void CloseTabItem(object sender)
    {
        if (sender is FrameworkElement frameworkElement 
            && frameworkElement.DataContext is SearchViewModel searchResultsViewModel)
        {
            ViewModel.CloseTab(searchResultsViewModel);
        }
    }

    private void TabItem_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.Source is TabItem tabItem)
        {
            if (Mouse.PrimaryDevice.LeftButton == MouseButtonState.Pressed)
            {
                DragDrop.DoDragDrop(tabItem, tabItem, DragDropEffects.All);
            }
        }
    }

    private void TabItem_Drop(object sender, DragEventArgs e)
    {
        if (e.Source is TabItem targetTabItem &&
            e.Data.GetData(typeof(TabItem)) is TabItem sourceTabItem &&
            !targetTabItem.Equals(sourceTabItem))
        {
            var sourceSearchResults = (SearchViewModel)sourceTabItem.DataContext;
            var targetSearchResults = (SearchViewModel)targetTabItem.DataContext;

            ViewModel.SearchController.MoveTo(sourceSearchResults, targetSearchResults);
        }
    }
}
