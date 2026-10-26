using GitCodeSearch.Model;
using Microsoft.Win32;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

#pragma warning disable WPF0001 // ThemeMode is marked as experimental
#pragma warning disable CA1416 // This call site is reachable on all platforms. '{0}' is only supported on: 'windows'.

namespace GitCodeSearch.Utilities;

public static class ThemeManager
{
    public const string AutoPreviewTheme = "auto";

    private const string PaletteSuffix = "Palette.xaml";

    private static bool isApplied_;
    private static ResourceDictionary? compactFluentResources_;

    public static bool IsDark { get; private set; }

    /// <summary>
    /// Raised after a theme switch at runtime. Styles with BasedOn a theme style must be rebuilt then.
    /// </summary>
    public static event EventHandler? ThemeChanged;

    /// <summary>
    /// Monaco theme for previews; "auto" follows the application theme.
    /// </summary>
    public static string PreviewTheme => Settings.Current.PreviewTheme == AutoPreviewTheme
        ? (IsDark ? "vs-dark" : "vs")
        : Settings.Current.PreviewTheme;

    public static void Initialize()
    {
        EventManager.RegisterClassHandler(typeof(TextBox), FrameworkElement.LoadedEvent, new RoutedEventHandler(CompactFluentTemplatePart));
        EventManager.RegisterClassHandler(typeof(TabItem), FrameworkElement.SizeChangedEvent, new RoutedEventHandler(CompactFluentTemplatePart));

        Apply(Settings.Current.Theme);

        SystemEvents.UserPreferenceChanged += (s, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && Settings.Current.Theme == AppTheme.System)
                Application.Current?.Dispatcher.BeginInvoke(() => Apply(AppTheme.System));
        };
    }

    /// <summary>
    /// Light keeps the classic WPF look, dark uses the Fluent dark theme for the standard controls.
    /// </summary>
    public static void Apply(AppTheme theme)
    {
        bool dark = theme == AppTheme.Dark || (theme == AppTheme.System && IsSystemDark());
        if (isApplied_ && dark == IsDark)
            return;

        bool isSwitch = isApplied_;
        isApplied_ = true;
        IsDark = dark;
        Application.Current.ThemeMode = dark ? ThemeMode.Dark : ThemeMode.None;

        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var palette = new ResourceDictionary { Source = new Uri($"pack://application:,,,/GitCodeSearch;component/Themes/{(dark ? "Dark" : "Light")}{PaletteSuffix}") };
        var current = dictionaries.FirstOrDefault(d => d.Source?.OriginalString.EndsWith(PaletteSuffix) == true);

        if (current == null)
            dictionaries.Insert(0, palette);
        else
            dictionaries[dictionaries.IndexOf(current)] = palette;

        if (compactFluentResources_ != null)
            dictionaries.Remove(compactFluentResources_);

        compactFluentResources_ = dark ? CreateCompactFluentResources() : null;

        if (compactFluentResources_ != null)
            dictionaries.Add(compactFluentResources_);

        if (isSwitch)
            ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// Copies the setters of the style onto the current theme style of the same type.
    /// </summary>
    public static Style Rebase(Style style)
    {
        var rebased = new Style(style.TargetType, Application.Current.TryFindResource(style.TargetType) as Style);

        foreach (var setterBase in style.Setters)
        {
            rebased.Setters.Add(setterBase switch
            {
                EventSetter eventSetter => new EventSetter(eventSetter.Event, eventSetter.Handler) { HandledEventsToo = eventSetter.HandledEventsToo },
                Setter setter => new Setter(setter.Property, setter.Value, setter.TargetName),
                _ => throw new NotSupportedException(setterBase.GetType().Name)
            });
        }

        return rebased;
    }

    /// <summary>
    /// Overrides the touch friendly Fluent sizes with the classic ones, so both themes have the same layout.
    /// Must be merged after the Fluent dictionary.
    /// </summary>
    private static ResourceDictionary CreateCompactFluentResources()
    {
        var resources = new ResourceDictionary
        {
            ["ControlContentThemeFontSize"] = SystemFonts.MessageFontSize,
            ["ContentControlFontSize"] = SystemFonts.MessageFontSize,
            ["DefaultDataGridFontSize"] = SystemFonts.MessageFontSize,
            ["TextControlThemeMinHeight"] = 0d,
            ["TextControlThemePadding"] = new Thickness(2, 0, 2, 0),
            ["ComboBoxPadding"] = new Thickness(6, 3, 5, 3),
            ["ComboBoxEditableTextPadding"] = new Thickness(4, 2, 30, 2),
            ["ComboBoxItemContentMargin"] = new Thickness(6, 2, 6, 2),
            ["ListBoxItemPadding"] = new Thickness(4, 1, 4, 1),
            ["ListViewItemPadding"] = new Thickness(4, 1, 4, 1),
            ["ListViewItemMinHeight"] = 0d,
            ["DataGridColumnHeaderMinHeight"] = 0d,
            ["GridViewColumnHeaderMinHeight"] = 0d,
            ["StatusBarItemPadding"] = new Thickness(3),
        };

        // these Fluent styles set the sizes directly instead of through resources
        AddDerivedStyle(resources, GridView.GridViewItemContainerStyleKey, typeof(ListViewItem), new Setter(FrameworkElement.MinHeightProperty, 0d));
        AddDerivedStyle(resources, typeof(StatusBar), typeof(StatusBar), new Setter(Control.PaddingProperty, new Thickness(0)));
        AddDerivedStyle(resources, typeof(DataGridCell), typeof(DataGridCell), new Setter(FrameworkElement.MinHeightProperty, 0d));
        AddDerivedStyle(resources, typeof(DataGridColumnHeader), typeof(DataGridColumnHeader),
            new Setter(FrameworkElement.MinHeightProperty, 0d), new Setter(Control.PaddingProperty, new Thickness(4, 3, 4, 4)));

        return resources;

        static void AddDerivedStyle(ResourceDictionary resources, object key, Type type, params Setter[] setters)
        {
            var style = new Style(type, Application.Current.TryFindResource(key) as Style);
            foreach (var setter in setters)
                style.Setters.Add(setter);
            resources[key] = style;
        }
    }

    /// <summary>
    /// Fixes the sizes hardcoded in the Fluent templates; template parts are recreated on a theme switch,
    /// so nothing has to be restored for the classic theme.
    /// </summary>
    private static void CompactFluentTemplatePart(object sender, RoutedEventArgs e)
    {
        if (!IsDark)
            return;

        switch (sender)
        {
            case TextBox { Name: "PART_EditableTextBox", TemplatedParent: ComboBox } textBox:
                textBox.Padding = new Thickness(6, 2, 30, 2);
                break;
            case TabItem tabItem when tabItem.Template?.FindName("Border", tabItem) is Border { MinHeight: > 0 } border:
                border.MinHeight = 0;
                border.Padding = new Thickness(6, 2.5, 6, 2.5);
                break;
        }
    }

    private static bool IsSystemDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
    }
}
