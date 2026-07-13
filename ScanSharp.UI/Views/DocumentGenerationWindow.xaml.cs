using Microsoft.Web.WebView2.Core;
using Newtonsoft.Json.Linq;
using ScanSharp.Core.Models;
using ScanSharp.UI.Services;
using ScanSharp.UI.ViewModels;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace ScanSharp.UI.Views
{
    public partial class DocumentGenerationWindow : Window
    {
        private readonly IDiagramRenderingService _diagramRenderingService;
        private readonly IDiagramExportService _diagramExportService;
        private readonly IDocumentDiagramRenderService _documentDiagramRenderService;
        private readonly Dictionary<string, DocumentDiagramAsset> _diagramAssetCache = new Dictionary<string, DocumentDiagramAsset>(StringComparer.OrdinalIgnoreCase);
        private Task _hostInitializationTask;
        private bool _lastThemeIsDark;

        public DocumentGenerationWindow(SolutionModel solution)
            : this(solution, new DiagramRenderingService(), new DiagramExportService(), new DocumentDiagramRenderService())
        {
        }

        public DocumentGenerationWindow(SolutionModel solution, IDiagramRenderingService diagramRenderingService, IDiagramExportService diagramExportService, IDocumentDiagramRenderService documentDiagramRenderService)
        {
            _diagramRenderingService = diagramRenderingService ?? throw new ArgumentNullException(nameof(diagramRenderingService));
            _diagramExportService = diagramExportService ?? throw new ArgumentNullException(nameof(diagramExportService));
            _documentDiagramRenderService = documentDiagramRenderService ?? throw new ArgumentNullException(nameof(documentDiagramRenderService));
            InitializeComponent();

            var viewModel = new DocumentGenerationViewModel(solution);
            AttachViewModel(viewModel);
            DataContext = viewModel;

            Loaded += OnLoaded;
            Activated += OnActivated;
            Closed += OnClosed;
        }

        private DocumentGenerationViewModel ViewModel => DataContext as DocumentGenerationViewModel;

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            _lastThemeIsDark = IsDarkTheme();
            await RenderSelectedDiagramAsync();
        }

        private async void OnActivated(object sender, EventArgs e)
        {
            var isDarkTheme = IsDarkTheme();
            if (isDarkTheme != _lastThemeIsDark)
            {
                _lastThemeIsDark = isDarkTheme;
                await RenderSelectedDiagramAsync();
            }
        }

        private void OnClosed(object sender, EventArgs e)
        {
            var viewModel = ViewModel;
            if (viewModel != null)
            {
                viewModel.DiagramRenderRequested -= HandleDiagramRenderRequested;
                viewModel.DiagramZoomChanged -= HandleDiagramZoomChanged;
                viewModel.ExportSvgRequested -= HandleExportSvgRequested;
                viewModel.ExportPngRequested -= HandleExportPngRequested;
                viewModel.FullscreenDiagramRequested -= HandleFullscreenRequested;
                viewModel.GenerateRequested -= HandleGenerateRequested;
            }

            Loaded -= OnLoaded;
            Activated -= OnActivated;
            Closed -= OnClosed;
        }

        private void AttachViewModel(DocumentGenerationViewModel viewModel)
        {
            viewModel.DiagramRenderRequested += HandleDiagramRenderRequested;
            viewModel.DiagramZoomChanged += HandleDiagramZoomChanged;
            viewModel.ExportSvgRequested += HandleExportSvgRequested;
            viewModel.ExportPngRequested += HandleExportPngRequested;
            viewModel.FullscreenDiagramRequested += HandleFullscreenRequested;
            viewModel.GenerateRequested += HandleGenerateRequested;
        }

        private async void HandleDiagramRenderRequested(object sender, EventArgs e)
        {
            await RenderSelectedDiagramAsync();
        }

        private async void HandleDiagramZoomChanged(object sender, EventArgs e)
        {
            var viewModel = ViewModel;
            if (viewModel == null || DiagramWebView.CoreWebView2 == null || !viewModel.HasDiagram)
            {
                return;
            }

            try
            {
                await DiagramWebView.ExecuteScriptAsync(_diagramRenderingService.BuildZoomScript(viewModel.DiagramZoom));
            }
            catch (Exception ex)
            {
                viewModel.SetDiagramError("Zoom update failed: " + ex.Message);
            }
        }

        private async void HandleExportSvgRequested(object sender, EventArgs e)
        {
            await ExportSvgAsync();
        }

        private async void HandleExportPngRequested(object sender, EventArgs e)
        {
            await ExportPngAsync();
        }

        private async void HandleGenerateRequested(object sender, EventArgs e)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            try
            {
                viewModel.StatusMessage = "Rendering diagram assets for document export...";
                var diagramAssets = await RenderDocumentDiagramAssetsAsync(viewModel);
                await viewModel.GenerateWithAssetsAsync(diagramAssets);
            }
            catch (Exception ex)
            {
                viewModel.SetDiagramError(ex.Message);
                viewModel.StatusMessage = "Document generation failed: " + ex.Message;
            }
        }

        private void HandleFullscreenRequested(object sender, EventArgs e)
        {
            var viewModel = ViewModel;
            if (viewModel == null || viewModel.SelectedDiagram == null)
            {
                return;
            }

            var window = new DiagramFullscreenWindow(viewModel.SelectedDiagram, IsDarkTheme(), _diagramRenderingService)
            {
                Owner = this
            };
            window.Show();
        }

        private async Task EnsureHostReadyAsync()
        {
            if (_hostInitializationTask != null)
            {
                await _hostInitializationTask;
                return;
            }

            _hostInitializationTask = WaitForTaskAsync(InitializeHostAsync(), TimeSpan.FromSeconds(20), "Diagram preview initialization timed out.");
            try
            {
                await _hostInitializationTask;
            }
            catch
            {
                _hostInitializationTask = null;
                throw;
            }
        }

        private async Task InitializeHostAsync()
        {
            await DiagramWebView.EnsureCoreWebView2Async();
            DiagramWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            DiagramWebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            DiagramWebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            DiagramWebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                _diagramRenderingService.AssetHostName,
                _diagramRenderingService.GetAssetRootDirectory(),
                CoreWebView2HostResourceAccessKind.Allow);

            var navigationCompletion = new TaskCompletionSource<bool>();
            EventHandler<CoreWebView2NavigationCompletedEventArgs> handler = null;
            handler = (s, e) =>
            {
                DiagramWebView.NavigationCompleted -= handler;
                if (e.IsSuccess)
                {
                    navigationCompletion.TrySetResult(true);
                }
                else
                {
                    navigationCompletion.TrySetException(new InvalidOperationException("Diagram host navigation failed."));
                }
            };

            DiagramWebView.NavigationCompleted += handler;
            DiagramWebView.NavigateToString(_diagramRenderingService.LoadHostHtml());
            await navigationCompletion.Task;
        }

        private async Task RenderSelectedDiagramAsync()
        {
            var viewModel = ViewModel;
            if (viewModel == null || !IsLoaded)
            {
                return;
            }

            try
            {
                viewModel.SetDiagramBusy(true);
                viewModel.SetDiagramError(string.Empty);
                await EnsureHostReadyAsync();

                var selectedDiagram = viewModel.SelectedDiagram;
                var title = selectedDiagram == null ? string.Empty : selectedDiagram.Title;
                var mermaidText = selectedDiagram == null ? string.Empty : selectedDiagram.MermaidText;
                await ExecuteAsyncScriptAsync(_diagramRenderingService.BuildRenderScript(title, mermaidText, IsDarkTheme(), viewModel.DiagramZoom));
            }
            catch (Exception ex)
            {
                viewModel.SetDiagramError(ex.Message);
                viewModel.StatusMessage = "Diagram preview unavailable: " + ex.Message;
            }
            finally
            {
                viewModel.SetDiagramBusy(false);
            }
        }

        private async Task ExportSvgAsync()
        {
            var viewModel = ViewModel;
            if (viewModel == null || viewModel.SelectedDiagram == null)
            {
                return;
            }

            try
            {
                viewModel.SetDiagramBusy(true);
                var svgMarkup = await _documentDiagramRenderService.RenderSvgAsync(viewModel.SelectedDiagram.Title, viewModel.SelectedDiagram.MermaidText, default(System.Threading.CancellationToken));
                if (string.IsNullOrWhiteSpace(svgMarkup))
                {
                    throw new InvalidOperationException("The rendered SVG is empty.");
                }

                var outputPath = _diagramExportService.GetSvgSavePath(BuildSafeFileName(viewModel.SelectedDiagram.Title, ".svg"));
                if (string.IsNullOrWhiteSpace(outputPath))
                {
                    return;
                }

                await Task.Run(() => _diagramExportService.WriteSvg(outputPath, svgMarkup));
                viewModel.StatusMessage = "Diagram exported: " + outputPath;
            }
            catch (Exception ex)
            {
                viewModel.SetDiagramError(ex.Message);
                viewModel.StatusMessage = "SVG export failed: " + ex.Message;
            }
            finally
            {
                viewModel.SetDiagramBusy(false);
            }
        }

        private async Task ExportPngAsync()
        {
            var viewModel = ViewModel;
            if (viewModel == null || viewModel.SelectedDiagram == null)
            {
                return;
            }

            try
            {
                viewModel.SetDiagramBusy(true);
                var base64Png = await ExecuteAsyncScriptAsync(_diagramRenderingService.BuildPngExtractionScript(2.5d));
                if (string.IsNullOrWhiteSpace(base64Png))
                {
                    throw new InvalidOperationException("The rendered PNG payload is empty.");
                }

                var outputPath = _diagramExportService.GetPngSavePath(BuildSafeFileName(viewModel.SelectedDiagram.Title, ".png"));
                if (string.IsNullOrWhiteSpace(outputPath))
                {
                    return;
                }

                await Task.Run(() => _diagramExportService.WritePng(outputPath, base64Png));
                viewModel.StatusMessage = "Diagram exported: " + outputPath;
            }
            catch (Exception ex)
            {
                viewModel.SetDiagramError(ex.Message);
                viewModel.StatusMessage = "PNG export failed: " + ex.Message;
            }
            finally
            {
                viewModel.SetDiagramBusy(false);
            }
        }

        private async Task<IList<DocumentDiagramAsset>> RenderDocumentDiagramAssetsAsync(DocumentGenerationViewModel viewModel)
        {
            var assets = new List<DocumentDiagramAsset>();
            var diagramItems = viewModel.DiagramItems
                .Where(d => !string.IsNullOrWhiteSpace(d.MermaidText) && !string.IsNullOrWhiteSpace(d.Key))
                .ToList();

            if (diagramItems.Count == 0 || string.IsNullOrWhiteSpace(viewModel.OutputDirectory))
            {
                return assets;
            }

            var assetFolderName = BuildSafeFileName(viewModel.SelectedDocumentType + "_assets", string.Empty);
            var assetDirectory = Path.Combine(viewModel.OutputDirectory, assetFolderName);
            Directory.CreateDirectory(assetDirectory);

            viewModel.SetDiagramBusy(true);
            try
            {
                foreach (var diagram in diagramItems)
                {
                    var asset = await GetOrRenderDiagramAssetAsync(diagram, assetDirectory, assetFolderName, false);
                    assets.Add(asset);
                }

                return assets;
            }
            finally
            {
                viewModel.SetDiagramBusy(false);
                await RenderSelectedDiagramAsync();
            }
        }

        private async Task<DocumentDiagramAsset> GetOrRenderDiagramAssetAsync(DiagramPreviewItem diagram, string assetDirectory, string assetFolderName, bool isDarkTheme)
        {
            var cacheKey = BuildDiagramCacheKey(diagram, isDarkTheme);
            DocumentDiagramAsset cachedAsset;
            if (_diagramAssetCache.TryGetValue(cacheKey, out cachedAsset))
            {
                var cachedRelativePath = string.IsNullOrWhiteSpace(cachedAsset.SvgPath) ? cachedAsset.ImagePath : cachedAsset.SvgPath;
                var cachedAbsolute = Path.Combine(assetDirectory, Path.GetFileName(cachedRelativePath));
                if (File.Exists(cachedAbsolute))
                {
                    return cachedAsset;
                }
            }

            string svgMarkup;
            try
            {
                svgMarkup = await _documentDiagramRenderService.RenderSvgAsync(diagram.Title, diagram.MermaidText, default(System.Threading.CancellationToken));
            }
            catch (Exception ex)
            {
                svgMarkup = _documentDiagramRenderService.BuildFallbackSvg(diagram.Title, diagram.MermaidText, ex.Message);
            }

            var baseFileName = BuildSafeFileName(diagram.Key, string.Empty);
            var svgAbsolutePath = Path.Combine(assetDirectory, baseFileName + ".svg");

            await Task.Run(() => _diagramExportService.WriteSvg(svgAbsolutePath, svgMarkup));

            var asset = new DocumentDiagramAsset
            {
                Key = diagram.Key,
                Title = diagram.Title,
                Caption = diagram.Caption,
                ImagePath = Path.Combine(assetFolderName, baseFileName + ".svg"),
                SvgPath = Path.Combine(assetFolderName, baseFileName + ".svg")
            };

            _diagramAssetCache[cacheKey] = asset;
            return asset;
        }

        private static string BuildDiagramCacheKey(DiagramPreviewItem diagram, bool isDarkTheme)
        {
            var payload = (diagram.Key ?? string.Empty) + "|" + (diagram.Title ?? string.Empty) + "|" + (isDarkTheme ? "dark" : "light") + "|" + (diagram.MermaidText ?? string.Empty);
            using (var sha = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(payload);
                return Convert.ToBase64String(sha.ComputeHash(bytes));
            }
        }

        private static bool IsDarkTheme()
        {
            return ThemeService.Instance.CurrentTheme == AppTheme.Dark;
        }

        private async Task<string> ExecuteAsyncScriptAsync(string scriptExpression)
        {
            if (string.IsNullOrWhiteSpace(scriptExpression))
            {
                return string.Empty;
            }

            await EnsureHostReadyAsync();

            var opId = Guid.NewGuid().ToString("N");
            var completion = new TaskCompletionSource<string>();
            EventHandler<CoreWebView2WebMessageReceivedEventArgs> handler = null;
            handler = (sender, args) =>
            {
                try
                {
                    var payload = JObject.Parse(args.WebMessageAsJson);
                    if (!string.Equals((string)payload["opId"], opId, StringComparison.Ordinal))
                    {
                        return;
                    }

                    DiagramWebView.CoreWebView2.WebMessageReceived -= handler;
                    var isSuccess = payload.Value<bool?>("success") ?? false;
                    if (isSuccess)
                    {
                        var valueToken = payload["value"];
                        var value = valueToken == null || valueToken.Type == JTokenType.Null
                            ? string.Empty
                            : valueToken.Type == JTokenType.String
                                ? valueToken.Value<string>() ?? string.Empty
                                : valueToken.ToString();
                        completion.TrySetResult(value);
                        return;
                    }

                    var error = payload.Value<string>("error");
                    completion.TrySetException(new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "Diagram script execution failed." : error));
                }
                catch (Exception ex)
                {
                    DiagramWebView.CoreWebView2.WebMessageReceived -= handler;
                    completion.TrySetException(ex);
                }
            };

            DiagramWebView.CoreWebView2.WebMessageReceived += handler;

            try
            {
                var wrappedScript =
                    "(async function(){" +
                    "try{" +
                    "const value = await (" + scriptExpression + ");" +
                    "chrome.webview.postMessage({ opId: '" + opId + "', success: true, value: value == null ? '' : value });" +
                    "}catch(error){" +
                    "chrome.webview.postMessage({ opId: '" + opId + "', success: false, error: error && error.message ? error.message : String(error) });" +
                    "}" +
                    "})();";

                await DiagramWebView.ExecuteScriptAsync(wrappedScript);
                return await completion.Task;
            }
            catch
            {
                DiagramWebView.CoreWebView2.WebMessageReceived -= handler;
                throw;
            }
        }

        private static async Task WaitForTaskAsync(Task task, TimeSpan timeout, string timeoutMessage)
        {
            var completedTask = await Task.WhenAny(task, Task.Delay(timeout));
            if (completedTask != task)
            {
                throw new TimeoutException(timeoutMessage);
            }

            await task;
        }

        private static string BuildSafeFileName(string title, string extension)
        {
            var fallback = string.IsNullOrWhiteSpace(title) ? "diagram" : title;
            var invalidChars = Path.GetInvalidFileNameChars();
            var safeName = new string(fallback.Select(ch => invalidChars.Contains(ch) ? '_' : ch).ToArray());
            return safeName + extension;
        }
    }
}
