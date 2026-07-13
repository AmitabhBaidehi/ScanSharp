using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using ScanSharp.UI.ViewModels;
using ScanSharp.UI.Views;

public static class ValidationHarness
{
    private static readonly string LogPath = Path.Combine(@"E:\Backup\ScanSharp", "artifacts", "validation", "validation-harness.log");

    [STAThread]
    public static int Main()
    {
        Exception failure = null;
        string outputFile = null;
        var app = new Application();
        Log("Harness start.");

        app.Startup += async (sender, args) =>
        {
            try
            {
                Log("Creating scanner.");
                var scanner = ScannerFactory.CreateDefault();
                Log("Scanning workspace.");
                var solution = await scanner.ScanFolderAsync(@"E:\Backup\ScanSharp");
                if (solution == null)
                {
                    throw new InvalidOperationException("Solution scan did not return a model.");
                }
                Log("Scan complete.");

                var outputDir = Path.Combine(@"E:\Backup\ScanSharp", "artifacts", "validation");
                Directory.CreateDirectory(outputDir);
                Log("Output directory ready: " + outputDir);

                var window = new DocumentGenerationWindow(solution)
                {
                    ShowInTaskbar = false
                };
                Log("Document window created.");

                window.Loaded += async (loadedSender, loadedArgs) =>
                {
                    try
                    {
                        Log("Window loaded.");
                        var vm = (DocumentGenerationViewModel)window.DataContext;
                        vm.OutputDirectory = outputDir;
                        vm.SelectedDocumentType = DocumentType.Hld;
                        vm.SelectedFormat = DocumentFormat.Pdf;
                        Log("VM configured. Waiting for preview.");

                        var previewDeadline = DateTime.UtcNow.AddMinutes(5);
                        while (vm.IsPreviewLoading && DateTime.UtcNow < previewDeadline)
                        {
                            Log("Preview loading. Status='" + vm.StatusMessage + "' Error='" + vm.DiagramErrorMessage + "'.");
                            await Task.Delay(500);
                        }

                        if (vm.IsPreviewLoading)
                        {
                            throw new TimeoutException("Preview still loading after timeout. Status='" + vm.StatusMessage + "' Error='" + vm.DiagramErrorMessage + "'.");
                        }

                        if (vm.HasDiagramError || !vm.HasDiagram)
                        {
                            throw new InvalidOperationException("Preview did not produce a diagram. Status='" + vm.StatusMessage + "' Error='" + vm.DiagramErrorMessage + "'.");
                        }
                        Log("Preview ready. Diagram title='" + vm.SelectedDiagram.Title + "'.");

                        var ensureMethod = typeof(DocumentGenerationWindow).GetMethod("EnsureHostReadyAsync", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (ensureMethod == null)
                        {
                            throw new MissingMethodException("DocumentGenerationWindow", "EnsureHostReadyAsync");
                        }
                        Log("Ensuring WebView host.");
                        await (Task)ensureMethod.Invoke(window, null);
                        Log("WebView host ready.");

                        var renderMethod = typeof(DocumentGenerationWindow).GetMethod("RenderDocumentDiagramAssetsAsync", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (renderMethod == null)
                        {
                            throw new MissingMethodException("DocumentGenerationWindow", "RenderDocumentDiagramAssetsAsync");
                        }

                        Log("Rendering document diagram assets.");
                        var renderTask = (Task<System.Collections.Generic.IList<DocumentDiagramAsset>>)renderMethod.Invoke(window, new object[] { vm });
                        var assets = await renderTask;
                        Log("Rendered diagram assets: " + assets.Count);
                        await vm.GenerateWithAssetsAsync(assets);
                        Log("GenerateWithAssetsAsync completed. Status='" + vm.StatusMessage + "'.");

                        if (vm.GeneratedFiles.Count == 0)
                        {
                            throw new InvalidOperationException("No generated document was produced. Status='" + vm.StatusMessage + "' Error='" + vm.DiagramErrorMessage + "'.");
                        }

                        outputFile = vm.GeneratedFiles[0];
                        Log("Generated file path: " + outputFile);
                        if (!File.Exists(outputFile))
                        {
                            throw new FileNotFoundException("Expected generated file was not found.", outputFile);
                        }
                        Log("Generated file verified on disk.");
                    }
                    catch (Exception ex)
                    {
                        Log("Failure in loaded handler: " + ex);
                        failure = ex;
                    }
                    finally
                    {
                        Log("Closing window and shutting down app.");
                        window.Close();
                        app.Shutdown();
                    }
                };

                window.Show();
                Log("Window shown.");
            }
            catch (Exception ex)
            {
                Log("Startup failure: " + ex);
                failure = ex;
                app.Shutdown();
            }
        };

        app.Run();
        Log("Application run loop ended.");

        if (failure != null)
        {
            Log("Harness exit with failure.");
            Console.Error.WriteLine(failure.ToString());
            return 1;
        }

        Log("Harness exit success.");
        Console.WriteLine(outputFile ?? string.Empty);
        return 0;
    }

    private static void Log(string message)
    {
        File.AppendAllText(LogPath, DateTime.Now.ToString("O") + " " + message + Environment.NewLine);
    }
}
