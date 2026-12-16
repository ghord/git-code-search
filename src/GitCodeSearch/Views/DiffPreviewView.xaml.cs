using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using Microsoft.Web.WebView2.Core;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using System.Windows.Controls;

#pragma warning disable CA1416 // Validate platform compatibility

namespace GitCodeSearch.Views
{
    internal partial class DiffPreviewView : UserControl
    {
        /// <summary>
        /// Monaco computes the diff in a web worker, which cannot be loaded from a file:// URL
        /// (Monaco would then fall back to computing large diffs on the page thread).
        /// </summary>
        private const string MonacoHostName = "monaco.gitcodesearch.example";

        public DiffPreviewView()
        {
            InitializeComponent();

            // the designer creates the view with the main window, but cannot start WebView2
            if (!DesignerProperties.GetIsInDesignMode(this))
                InitializeAsync();
        }

        private async void InitializeAsync()
        {
            try
            {
                var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(Path.GetTempPath(), "GitCodeSearch"))
                    .ConfigureAwait(true);
                await WebView.EnsureCoreWebView2Async(environment)
                    .ConfigureAwait(true);

                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(MonacoHostName,
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Monaco"), CoreWebView2HostResourceAccessKind.Allow);

                WebView.NavigationCompleted += async (o, e) => await LoadDiffToEditor()
                    .ConfigureAwait(true);
                WebView.Source = new Uri($"https://{MonacoHostName}/diff.html");
            }
            catch (Exception e) when (e is WebView2RuntimeNotFoundException or COMException or InvalidOperationException or ArgumentException
                or IOException or UnauthorizedAccessException)
            {
                // an async void method would take the application down, without WebView2 only the preview stays empty
                Debug.WriteLine(e);
            }
        }

        private async void UserControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            await LoadDiffToEditor()
                .ConfigureAwait(true);
        }

        private async Task LoadDiffToEditor()
        {
            if (WebView.CoreWebView2 != null && DataContext is DiffPreviewViewModel viewModel)
            {
                await WebView.ExecuteScriptAsync(CreateJavascriptToLoadDiff(viewModel))
                    .ConfigureAwait(true);
            }
        }

        private static string CreateJavascriptToLoadDiff(DiffPreviewViewModel viewModel)
        {
            var searchResult = viewModel.SearchResult;
            var query = searchResult.HistoryQuery;

            string language = PreviewLanguages.FromFileName(searchResult.Path);

            return $"loadDiffToEditor('{language}', '{Encode(ThemeManager.PreviewTheme)}', " +
                   $"'{Encode(viewModel.Original)}', '{Encode(viewModel.Modified)}', " +
                   $"'{Encode(query.Expression)}', {Bool(query.IsRegex)}, {Bool(query.IsCaseSensitive)})";
        }

        private static string Encode(string text) => HttpUtility.JavaScriptStringEncode(text);

        private static string Bool(bool value) => value ? "true" : "false";
    }
}
