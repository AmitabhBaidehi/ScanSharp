using Microsoft.Web.WebView2.Core;
using ScanSharp.UI.Services;
using ScanSharp.UI.ViewModels;
using System;
using System.Threading.Tasks;
using System.Windows;

namespace ScanSharp.UI.Views
{
    public partial class DiagramFullscreenWindow : Window
    {
        private readonly DiagramPreviewItem _diagram;
        private readonly bool _isDarkTheme;
        private readonly IDiagramRenderingService _diagramRenderingService;
        private double _zoom = 1.0d;

        public DiagramFullscreenWindow(DiagramPreviewItem diagram, bool isDarkTheme, IDiagramRenderingService diagramRenderingService)
        {
            _diagram = diagram ?? throw new ArgumentNullException(nameof(diagram));
            _isDarkTheme = isDarkTheme;
            _diagramRenderingService = diagramRenderingService ?? throw new ArgumentNullException(nameof(diagramRenderingService));
            InitializeComponent();
            Loaded += OnLoaded;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            TitleText.Text = _diagram.Title;
            await FullscreenWebView.EnsureCoreWebView2Async();
            FullscreenWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            FullscreenWebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            FullscreenWebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                _diagramRenderingService.AssetHostName,
                _diagramRenderingService.GetAssetRootDirectory(),
                CoreWebView2HostResourceAccessKind.Allow);

            var navigationCompletion = new TaskCompletionSource<bool>();
            EventHandler<CoreWebView2NavigationCompletedEventArgs> handler = null;
            handler = (s, args) =>
            {
                FullscreenWebView.NavigationCompleted -= handler;
                navigationCompletion.TrySetResult(args.IsSuccess);
            };

            FullscreenWebView.NavigationCompleted += handler;
            FullscreenWebView.NavigateToString(_diagramRenderingService.LoadHostHtml());
            await navigationCompletion.Task;
            await RenderAsync();
        }

        private async Task RenderAsync()
        {
            await FullscreenWebView.ExecuteScriptAsync(_diagramRenderingService.BuildRenderScript(_diagram.Title, _diagram.MermaidText, _isDarkTheme, _zoom));
        }

        private async void ZoomOut_Click(object sender, RoutedEventArgs e)
        {
            _zoom = Math.Max(0.4d, _zoom - 0.15d);
            await FullscreenWebView.ExecuteScriptAsync(_diagramRenderingService.BuildZoomScript(_zoom));
        }

        private async void ZoomIn_Click(object sender, RoutedEventArgs e)
        {
            _zoom = Math.Min(2.5d, _zoom + 0.15d);
            await FullscreenWebView.ExecuteScriptAsync(_diagramRenderingService.BuildZoomScript(_zoom));
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
