using ScanSharp.Core.Models;
using ScanSharp.Core.Rules;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Scanner
{
    /// <summary>
    /// Independent scanner implementation for analyzing SharePoint 2016 solutions,
    /// WSP packages, master pages, WebParts, and C# source code against all 50 SharePoint SE rules.
    /// Reuses ScanSharp's core Roslyn / AST / FileContext engine pipeline.
    /// </summary>
    public class SPMigrationScanner : ISPMigrationScanner
    {
        private readonly SolutionScanner _solutionScanner;
        private readonly SPMigrationScoreEngine _scoreEngine;
        private readonly WspCabExtractor _wspExtractor;

        public SPMigrationScanner(SolutionScanner solutionScanner)
        {
            _solutionScanner = solutionScanner ?? throw new ArgumentNullException(nameof(solutionScanner));
            _scoreEngine = new SPMigrationScoreEngine();
            _wspExtractor = new WspCabExtractor();
        }

        public async Task<SPMigrationAnalysisResult> ScanSharePointSolutionAsync(
            string targetPath,
            IProgress<ScanProgressReport> progress = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
                throw new ArgumentException("Target path must not be empty.", nameof(targetPath));

            string workingFolder = targetPath;
            bool isTempExtracted = false;

            // If a .wsp Cabinet solution file is provided, unpack it to temporary directory
            if (File.Exists(targetPath) && targetPath.EndsWith(".wsp", StringComparison.OrdinalIgnoreCase))
            {
                workingFolder = Path.Combine(Path.GetTempPath(), "ScanSharp_WspUnpacked_" + Guid.NewGuid().ToString("N"));
                bool extracted = _wspExtractor.ExtractWsp(targetPath, workingFolder);
                if (!extracted)
                {
                    throw new InvalidOperationException($"Failed to extract SharePoint WSP package: {targetPath}");
                }
                isTempExtracted = true;
            }

            try
            {
                // Execute solution scanner over working folder
                var solutionModel = await _solutionScanner.ScanFolderAsync(workingFolder, cancellationToken);
                var scanResult = await _solutionScanner.ScanAsync(solutionModel, progress, cancellationToken);

                // Filter issues to KEEP ONLY enabled SharePoint SE Migration rule IDs (SPMxxx)
                var enabledSpRuleIds = new HashSet<string>(
                    _solutionScanner.RuleEngine.Rules
                        .Where(r => r.IsEnabled)
                        .Select(r => r.RuleId),
                    StringComparer.OrdinalIgnoreCase);

                var issues = (scanResult.Issues ?? new List<CodeIssue>())
                    .Where(i => enabledSpRuleIds.Contains(i.RuleId))
                    .ToList();

                int totalFiles = solutionModel.Projects?.Sum(p => p.Files?.Count ?? 0) ?? 1;
                totalFiles = Math.Max(1, totalFiles);

                int totalLOC = 0;
                if (solutionModel.Projects != null)
                {
                    foreach (var file in solutionModel.Projects.SelectMany(p => p.Files ?? new List<string>()))
                    {
                        try { if (File.Exists(file)) totalLOC += File.ReadAllLines(file).Length; } catch { }
                    }
                }
                if (totalLOC < 100) totalLOC = Math.Max(100, totalFiles * 50);

                // Compute readiness grade, density per 1,000 LOC, and refactoring effort
                var result = _scoreEngine.Calculate(issues, totalFiles, totalLOC);
                result.TotalProjects = solutionModel.Projects?.Count ?? 0;
                result.Projects = solutionModel.Projects ?? new List<ProjectModel>();
                result.RuleTelemetry = scanResult.RuleTelemetry ?? new List<RuleExecutionTelemetry>();
                if (scanResult.Summary != null)
                {
                    result.CSharpFiles = scanResult.Summary.CSharpFiles;
                    result.AspxFiles = scanResult.Summary.AspxFiles;
                    result.JavaScriptFiles = scanResult.Summary.JavaScriptFiles;
                    result.CssFiles = scanResult.Summary.CssFiles;
                    result.ConfigFiles = scanResult.Summary.ConfigFiles;
                    result.XmlFiles = scanResult.Summary.XmlFiles;
                }
                return result;
            }
            finally
            {
                if (isTempExtracted && Directory.Exists(workingFolder))
                {
                    try { Directory.Delete(workingFolder, true); } catch { }
                }
            }
        }
    }
}
