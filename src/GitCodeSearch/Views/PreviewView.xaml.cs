using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using Microsoft.Web.WebView2.Core;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

#pragma warning disable CA1416 // Validate platform compatibility

namespace GitCodeSearch.Views;

/// <summary>
/// Interaction logic for PreviewView.xaml
/// </summary>
internal partial class PreviewView : UserControl
{
    public PreviewView()
    {
        InitializeComponent();

        // the designer creates the view with the main window, but cannot start WebView2
        if (!DesignerProperties.GetIsInDesignMode(this))
            InitializeAsync();

        // "5 minutes ago" of the blame grows while the preview stays open; the timer runs only while the view is shown
        _blameAgeTimer = new DispatcherTimer(TimeSpan.FromMinutes(1), DispatcherPriority.Background, (_, _) =>
            (DataContext as PreviewViewModel)?.RefreshBlameAge(), Dispatcher);
        _blameAgeTimer.Stop();
        Loaded += (_, _) => _blameAgeTimer.Start();
        Unloaded += (_, _) => _blameAgeTimer.Stop();
    }

    private readonly DispatcherTimer _blameAgeTimer;

    private CoreWebView2Environment? _environment;

    /// <summary>
    /// The model whose file content is in the editor, moving within that file does not reload it.
    /// </summary>
    private PreviewViewModel? _loadedViewModel;

    private async void InitializeAsync()
    {
        try
        {
            _environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(Path.GetTempPath(), "GitCodeSearch"))
                .ConfigureAwait(true);
            await WebView.EnsureCoreWebView2Async(_environment)
                .ConfigureAwait(true);

            WebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
            WebView.NavigationCompleted += async (o, e) =>
            {
                _loadedViewModel = null;
                await LoadContentToEditor()
                    .ConfigureAwait(true);
            };
            WebView.Source = new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Monaco\index.html"));
        }
        catch (Exception e) when (e is WebView2RuntimeNotFoundException or COMException or InvalidOperationException or ArgumentException
            or IOException or UnauthorizedAccessException)
        {
            // an async void method would take the application down, without WebView2 only the preview stays empty
            System.Diagnostics.Debug.WriteLine(e);
        }
    }

    private async void UserControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        await LoadContentToEditor()
            .ConfigureAwait(true);
    }

    private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F8 && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            Navigate(Keyboard.Modifiers == ModifierKeys.Shift ? "prev" : "next");
            e.Handled = true;
        }
    }

    private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        Navigate(e.TryGetWebMessageAsString());
    }

    private void Navigate(string message)
    {
        if (DataContext is not PreviewViewModel viewModel)
            return;

        var command = message switch
        {
            "next" => viewModel.NextHitCommand,
            "prev" => viewModel.PreviousHitCommand,
            _ => null
        };

        if (command?.CanExecute(null) == true)
            command.Execute(null);
    }

    private async Task LoadContentToEditor()
    {
        if (WebView.CoreWebView2 != null && DataContext is PreviewViewModel viewModel)
        {
            string javaScript = viewModel.SharesContentWith(_loadedViewModel)
                ? CreateJavascriptToShowHit(viewModel)
                : CreateJavascriptToLoadContent(viewModel);
            _loadedViewModel = viewModel;
            await WebView.ExecuteScriptAsync(javaScript)
                .ConfigureAwait(true);
        }
    }

    private static string CreateJavascriptToLoadContent(PreviewViewModel viewModel)
    {
        FileContentSearchResult searchResult = viewModel.SearchResult;

        string language = PreviewLanguages.FromFileName(searchResult.FullPath);
        string content = HttpUtility.JavaScriptStringEncode(viewModel.Content);
        string expression = HttpUtility.JavaScriptStringEncode(searchResult.Expression);
        string matchCase = searchResult.Query.IsCaseSensitive ? "true" : "false";
        string isRegex = searchResult.Query.IsRegex ? "true" : "false";

        return $@"loadContentToEditor('{language}', {searchResult.Line}, {searchResult.Column}, 
                                           {searchResult.Length}, '{ThemeManager.PreviewTheme}', '{content}',
                                           '{expression}', {matchCase}, {isRegex}, {SerializeHits(viewModel)})";
    }

    private static string CreateJavascriptToShowHit(PreviewViewModel viewModel)
    {
        FileContentSearchResult searchResult = viewModel.SearchResult;
        return $"showHit({searchResult.Line}, {searchResult.Column}, {searchResult.Length}, {SerializeHits(viewModel)})";
    }

    private static string SerializeHits(PreviewViewModel viewModel)
    {
        return JsonSerializer.Serialize(viewModel.Hits.Select(hit => new { line = hit.Line, column = hit.Column, length = hit.Length }));
    }
}
