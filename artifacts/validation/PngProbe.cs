using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using ScanSharp.UI.Services;
using ScanSharp.UI.ViewModels;
using ScanSharp.UI.Views;

public static class PngProbe
{
    private static readonly string LogPath = Path.Combine(@"E:\Backup\ScanSharp", "artifacts", "validation", "png-probe.log");

    [STAThread]
    public static int Main()
    {
        Exception failure = null;
        var app = new Application();
        Log("Probe start.");

        app.Startup += async (sender, args) =>
        {
            try
            {
                Log("Creating scanner.");
                var scanner = ScannerFactory.CreateDefault();
                var solution = await scanner.ScanFolderAsync(@"E:\Backup\ScanSharp");
                Log("Scan complete.");
                var window = new DocumentGenerationWindow(solution) { ShowInTaskbar = false };
                window.Loaded += async (ls, la) =>
                {
                    try
                    {
                        Log("Window loaded.");
                        var vm = (DocumentGenerationViewModel)window.DataContext;
                        vm.SelectedDocumentType = DocumentType.Hld;
                        var previewDeadline = DateTime.UtcNow.AddMinutes(5);
                        while (vm.IsPreviewLoading && DateTime.UtcNow < previewDeadline)
                        {
                            Log("Preview loading. Status='" + vm.StatusMessage + "' Error='" + vm.DiagramErrorMessage + "'.");
                            await Task.Delay(500);
                        }
                        Log("Preview done. HasDiagram=" + vm.HasDiagram + " Error='" + vm.DiagramErrorMessage + "'.");

                        var ensureMethod = typeof(DocumentGenerationWindow).GetMethod("EnsureHostReadyAsync", BindingFlags.Instance | BindingFlags.NonPublic);
                        await (Task)ensureMethod.Invoke(window, null);
                        Log("Host ready.");

                        var webViewField = typeof(DocumentGenerationWindow).GetField("DiagramWebView", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        var renderingField = typeof(DocumentGenerationWindow).GetField("_diagramRenderingService", BindingFlags.Instance | BindingFlags.NonPublic);
                        var webView = webViewField.GetValue(window);
                        var rendering = (IDiagramRenderingService)renderingField.GetValue(window);
                        var execute = webView.GetType().GetMethod("ExecuteScriptAsync");
                        var rawSvg = (Task<string>)execute.Invoke(webView, new object[] { rendering.BuildSvgExtractionScript() });
                        var svgResult = await rawSvg;
                        Log("Raw SVG result: " + svgResult);
                        var raw = (Task<string>)execute.Invoke(webView, new object[] { rendering.BuildPngExtractionScript(2.0d) });
                        var scriptResult = await raw;
                        Log("Raw PNG result: " + scriptResult);
                        Console.WriteLine(scriptResult);
                    }
                    catch (Exception ex)
                    {
                        Log("Failure: " + ex);
                        failure = ex;
                    }
                    finally
                    {
                        Log("Closing window.");
                        window.Close();
                        app.Shutdown();
                    }
                };
                window.Show();
            }
            catch (Exception ex)
            {
                Log("Startup failure: " + ex);
                failure = ex;
                app.Shutdown();
            }
        };

        app.Run();
        Log("Run loop ended.");

        if (failure != null)
        {
            Console.Error.WriteLine(failure.ToString());
            return 1;
        }

        return 0;
    }

    private static void Log(string message)
    {
        File.AppendAllText(LogPath, DateTime.Now.ToString("O") + " " + message + Environment.NewLine);
    }
}
