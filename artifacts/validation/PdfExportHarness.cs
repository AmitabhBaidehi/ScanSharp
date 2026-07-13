using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using ScanSharp.Core.Scanner;
using ScanSharp.Core.Services;
using ScanSharp.UI.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

public static class PdfExportHarness
{
    public static int Main()
    {
        try
        {
            Run().GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private static async System.Threading.Tasks.Task Run()
    {
        var root = @"E:\Backup\ScanSharp";
        var outputDirectory = Path.Combine(root, "artifacts", "validation", "pdf-export");
        Directory.CreateDirectory(outputDirectory);

        var scanner = ScannerFactory.CreateDefault();
        var solution = await scanner.ScanFolderAsync(root, CancellationToken.None);
        var designExtractor = new DesignExtractorService();
        var designModel = await designExtractor.ExtractAsync(solution, CancellationToken.None);
        var diagramGenerator = new DiagramGeneratorService();
        var renderer = new DocumentDiagramRenderService();

        var assets = new List<DocumentDiagramAsset>
        {
            await RenderDiagramAsync(renderer, outputDirectory, DocumentDiagramKeys.HldArchitecture, "Layered Architecture", "Layered architecture showing UI, business, data, and shared platform responsibilities.", diagramGenerator.GenerateLayeredArchitectureDiagram(designModel)),
            await RenderDiagramAsync(renderer, outputDirectory, DocumentDiagramKeys.HldFlow, "Solution Collaboration", "Request flow view showing how major projects collaborate during execution.", diagramGenerator.GenerateProjectDependencyDiagram(designModel))
        };

        var generator = new HldGenerator();
        var files = generator.Generate(designModel, outputDirectory, DocumentFormat.Pdf, assets);
        foreach (var file in files)
        {
            Console.WriteLine(file);
        }
    }

    private static async System.Threading.Tasks.Task<DocumentDiagramAsset> RenderDiagramAsync(
        DocumentDiagramRenderService renderer,
        string outputDirectory,
        string key,
        string title,
        string caption,
        string mermaidText)
    {
        var svg = await renderer.RenderSvgAsync(title, mermaidText, CancellationToken.None);
        var fileName = key.Replace('.', '_') + ".svg";
        var path = Path.Combine(outputDirectory, fileName);
        File.WriteAllText(path, svg);

        return new DocumentDiagramAsset
        {
            Key = key,
            Title = title,
            Caption = caption,
            ImagePath = fileName,
            SvgPath = fileName
        };
    }
}
