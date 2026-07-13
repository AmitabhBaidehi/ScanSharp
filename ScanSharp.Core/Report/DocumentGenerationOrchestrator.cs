using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Orchestrates offline design document generation from Roslyn-extracted structure.
    /// </summary>
    public class DocumentGenerationOrchestrator
    {
        private readonly IDesignExtractorService _designExtractorService;
        private readonly ReadmeGenerator _readmeGenerator;
        private readonly HldGenerator _hldGenerator;
        private readonly LldGenerator _lldGenerator;

        public DocumentGenerationOrchestrator(IDesignExtractorService designExtractorService)
            : this(designExtractorService, new CodebaseInsightsService(), new DiagramGeneratorService())
        {
        }

        public DocumentGenerationOrchestrator(IDesignExtractorService designExtractorService, ICodebaseInsightsService insightsService, IDiagramGeneratorService diagramGeneratorService)
        {
            _designExtractorService = designExtractorService ?? throw new ArgumentNullException(nameof(designExtractorService));
            _readmeGenerator = new ReadmeGenerator(insightsService, diagramGeneratorService);
            _hldGenerator = new HldGenerator(insightsService, diagramGeneratorService);
            _lldGenerator = new LldGenerator(diagramGeneratorService);
        }

        public async Task<DocumentGenerationResult> GenerateAsync(DocumentGenerationRequest request, IProgress<string> progress, CancellationToken ct)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.Solution == null) throw new ArgumentNullException(nameof(request.Solution));
            if (string.IsNullOrWhiteSpace(request.OutputDirectory)) throw new ArgumentException("Output directory is required.", nameof(request));

            var stopwatch = Stopwatch.StartNew();
            var result = new DocumentGenerationResult
            {
                Success = true,
                IsOffline = true
            };

            try
            {
                if (!Directory.Exists(request.OutputDirectory))
                {
                    Directory.CreateDirectory(request.OutputDirectory);
                }

                progress?.Report("Extracting solution design from source code...");
                var designModel = await _designExtractorService.ExtractAsync(request.Solution, ct);
                ct.ThrowIfCancellationRequested();

                progress?.Report("Generating " + request.DocumentType + " in " + request.Format + " format...");
                var diagramAssets = request.DiagramAssets ?? new List<DocumentDiagramAsset>();

                List<string> files;
                switch (request.DocumentType)
                {
                    case DocumentType.Readme:
                        files = _readmeGenerator.Generate(designModel, request.OutputDirectory, request.Format, diagramAssets);
                        break;
                    case DocumentType.Hld:
                        files = _hldGenerator.Generate(designModel, request.OutputDirectory, request.Format, diagramAssets);
                        break;
                    case DocumentType.Lld:
                        files = _lldGenerator.Generate(designModel, request.OutputDirectory, request.Format, diagramAssets);
                        break;
                    default:
                        throw new InvalidOperationException("Unsupported document type: " + request.DocumentType);
                }

                result.GeneratedFilePaths.AddRange(files);
                result.Duration = stopwatch.Elapsed;
                progress?.Report("Design document generated successfully.");
            }
            catch (OperationCanceledException)
            {
                result.Success = false;
                result.Errors.Add("Generation canceled by user.");
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Errors.Add("Critical error: " + ex.Message);
                progress?.Report("Error: " + ex.Message);
            }
            finally
            {
                stopwatch.Stop();
                result.Duration = stopwatch.Elapsed;
            }

            return result;
        }
    }
}
