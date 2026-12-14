using GitCodeSearch.Model;
using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using Microsoft.Web.WebView2.Core;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

#pragma warning disable CA1416 // Validate platform compatibility

namespace GitCodeSearch.Views
{
    /// <summary>
    /// Interaction logic for PreviewView.xaml
    /// </summary>
    public partial class PreviewView : UserControl
    {
        public PreviewView()
        {
            InitializeComponent();

            // the designer creates the view with the main window, but cannot start WebView2
            if (!DesignerProperties.GetIsInDesignMode(this))
                InitializeAsync();
        }

        private CoreWebView2Environment? _environment;

        /// <summary>
        /// The model whose file content is in the editor, moving within that file does not reload it.
        /// </summary>
        private PreviewViewModel? _loadedViewModel;

        private async void InitializeAsync()
        {
            try
            {
                _environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(Path.GetTempPath(), "GitCodeSearch"));
                await WebView.EnsureCoreWebView2Async(_environment);

                WebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                WebView.NavigationCompleted += async (o, e) =>
                {
                    _loadedViewModel = null;
                    await LoadContentToEditor();
                };
                WebView.Source = new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Monaco\index.html"));
            }
            catch (Exception e)
            {
                // an async void method would take the application down, without WebView2 only the preview stays empty
                System.Diagnostics.Debug.WriteLine(e);
            }
        }

        private async void UserControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            await LoadContentToEditor();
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
                await WebView.ExecuteScriptAsync(javaScript);
            }
        }

        private static string CreateJavascriptToLoadContent(PreviewViewModel viewModel)
        {
            FileContentSearchResult searchResult = viewModel.SearchResult;

            string language = DetectLanguageFromFileName(searchResult.FullPath);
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

        internal static string DetectLanguageFromFileName(string fullPath)
        {
            var extension = Path.GetExtension(fullPath);
            switch (extension)
            {
                case ".cs":
                    return "csharp";

                case ".js":
                    return "javascript";

                case ".css":
                    return "css";

                case ".sql":
                    return "sql";

                case ".py":
                    return "python";

                case ".java":
                    return "java";

                case ".cpp":
                case ".h":
                    return "cpp";

                case ".ps1":
                    return "powershell";

                case ".ts":
                    return "typescript";

                case ".build":
                case ".xml":
                case ".xsl":
                case ".ism":
                case ".csproj":
                case ".dcproj":
                case ".nuspec":
                case ".include":
                case ".resx":
                case ".targets":
                case ".wsdl":
                case ".props":
                    return "xml";

                case ".html":
                    return "html";

                case ".md":
                    return "markdown";

                case ".bat":
                case ".cmd":
                    return "bat";

                case ".json":
                    return "json";

                case ".yml":
                case ".yaml":
                    return "yaml";

                case ".sh":
                    return "shell";

                case "":
                    if(Path.GetFileNameWithoutExtension(fullPath).Equals("Dockerfile", StringComparison.OrdinalIgnoreCase))
                        return "dockerfile";
                    else
                        return "plaintext";

                default:
                    return "plaintext";
            }
        }
    }
}
