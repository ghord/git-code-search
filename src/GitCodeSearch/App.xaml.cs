using GitCodeSearch.Utilities;
using System;
using System.Threading.Tasks;
using System.Windows;

namespace GitCodeSearch;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
internal partial class App : Application
{
    public App()
    {
        Startup += (o, e) =>
        {
            SettingsManager.LoadSettings();
            ThemeManager.Initialize();
        };
        Exit += (o, e) => SettingsManager.SaveSettings();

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
        AppDomain.CurrentDomain.UnhandledException += (o, e) => SettingsManager.SaveSettings();
    }
}
