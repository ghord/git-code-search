using GitCodeSearch.Utilities;
using System.Windows;

namespace GitCodeSearch;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    public App()
    {
        Startup += (o, e) =>
        {
            SettingsManager.LoadSettings();
            ThemeManager.Initialize();
        };
        Exit += (o, e) => SettingsManager.SaveSettings();
    }
}
