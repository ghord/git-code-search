using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Windows.Forms;

namespace GitCodeSearch.Utilities;

/// <summary>
/// The icon of the application in the notification area, shown while it runs: a click brings up the window,
/// its menu opens the window or ends the application. WPF has no such icon, the one of Windows Forms is used.
/// </summary>
[SuppressMessage("Globalization", "CA1303:Do not pass literals as localized parameters",
    Justification = "The application is not localized, all its texts are written in English in the code and XAML.")]
internal sealed class TrayIcon : IDisposable
{
    private const string Title = "Git Code Search";

    private readonly NotifyIcon notifyIcon_;
    private readonly ContextMenuStrip menu_;

    /// <param name="open">Brings up the window.</param>
    /// <param name="exit">Ends the application.</param>
    public TrayIcon(Action open, Action exit)
    {
        menu_ = new ContextMenuStrip();
        var openItem = menu_.Items.Add("Open Git Code Search", null, (s, e) => open());
        openItem.Font = new Font(openItem.Font, System.Drawing.FontStyle.Bold);
        menu_.Items.Add(new ToolStripSeparator());
        menu_.Items.Add("Exit", null, (s, e) => exit());

        notifyIcon_ = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = Title,
            ContextMenuStrip = menu_,
            Visible = true,
        };
        notifyIcon_.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                open();
        };
    }

    /// <summary>
    /// Tells once that the closed window keeps the application running, so its shortcut still works.
    /// </summary>
    public void ShowStillRunning(string shortcut) =>
        notifyIcon_.ShowBalloonTip(5000, Title,
            string.IsNullOrEmpty(shortcut)
                ? "Still running in the notification area. Exit it from the menu of its icon."
                : $"Still running in the notification area, {shortcut} brings it up. Exit it from the menu of its icon.",
            ToolTipIcon.Info);

    /// <summary>
    /// The icon of the application, from its resources; the small size of the notification area is taken from it.
    /// </summary>
    private static Icon LoadIcon()
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/GitCodeSearch.ico"));
        if (resource == null)
            return SystemIcons.Application;

        using var stream = resource.Stream;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    public void Dispose()
    {
        // without hiding, the icon stays in the notification area until the mouse moves over it
        notifyIcon_.Visible = false;
        notifyIcon_.Icon?.Dispose();
        notifyIcon_.Dispose();
        menu_.Dispose();
    }
}
