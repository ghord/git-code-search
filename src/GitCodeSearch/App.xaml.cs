using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GitCodeSearch;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "The application object lives as long as the process; its Exit handler disposes the fields.")]
internal partial class App : Application
{
    /// <summary>
    /// Held while the first instance runs; "Local" names are per session of Windows, so every signed-in user has an instance of their own.
    /// </summary>
    private const string InstanceMutexName = @"Local\GitCodeSearch.Instance";

    /// <summary>
    /// Set by a second instance, which then ends: the first one brings up its window.
    /// </summary>
    private const string BringUpEventName = @"Local\GitCodeSearch.BringUp";

    private const int ASFW_ANY = -1;

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);

    private Mutex? instanceMutex_;
    private EventWaitHandle? bringUpEvent_;
    private RegisteredWaitHandle? bringUpWait_;

    /// <summary>
    /// Only the first instance loads and saves the settings; a second one would save the defaults over them.
    /// </summary>
    private bool isFirstInstance_;

    public App()
    {
        Startup += (o, e) =>
        {
            if (!TryBecomeFirstInstance())
            {
                Shutdown();
                return;
            }

            SettingsManager.LoadSettings();
            ThemeManager.Initialize();
            ShowMainWindow(background: e.Args.Contains(StartupRegistration.BackgroundArgument) && Settings.Current.RunInBackground);
        };
        Exit += (o, e) =>
        {
            bringUpWait_?.Unregister(null);
            bringUpEvent_?.Dispose();
            instanceMutex_?.Dispose();

            if (isFirstInstance_)
                SettingsManager.SaveSettings();
        };

        DispatcherUnhandledException += (o, e) =>
        {
            ErrorReporter.Report(e.Exception);
            e.Handled = true;
        };

        // found late by the garbage collector, long after the action failed, so only logged; Forget reports the tasks started without waiting
        TaskScheduler.UnobservedTaskException += (o, e) =>
        {
            System.Diagnostics.Debug.WriteLine(e.Exception);
            e.SetObserved();
        };

        // an error on another thread ends the application, the settings changed since the start are kept at least
        AppDomain.CurrentDomain.UnhandledException += (o, e) =>
        {
            if (isFirstInstance_)
                SettingsManager.SaveSettings();
        };
    }

    /// <summary>
    /// The application runs once: a second start (e.g. from the Start menu while it waits in the notification area)
    /// brings up the window of the first one and ends.
    /// </summary>
    private bool TryBecomeFirstInstance()
    {
        instanceMutex_ = new Mutex(initiallyOwned: true, InstanceMutexName, out bool createdNew);
        if (createdNew)
        {
            isFirstInstance_ = true;
            bringUpEvent_ = new EventWaitHandle(false, EventResetMode.AutoReset, BringUpEventName);
            return true;
        }

        // the first instance may take the foreground, which a process not started by the user may not
        _ = AllowSetForegroundWindow(ASFW_ANY);
        if (EventWaitHandle.TryOpenExisting(BringUpEventName, out var bringUp))
        {
            using (bringUp)
                bringUp.Set();
        }

        return false;
    }

    private void ShowMainWindow(bool background)
    {
        var window = new MainWindow();
        MainWindow = window;

        if (background)
            window.StartInBackground();
        else
            window.Show();

        bringUpWait_ = ThreadPool.RegisterWaitForSingleObject(bringUpEvent_!,
            (state, timedOut) => Dispatcher.BeginInvoke(() => window.BringUp()), null, Timeout.Infinite, executeOnlyOnce: false);
    }
}
