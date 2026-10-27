using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Adapter for generating SharePoint 2016 to SE Migration Audit PDF &amp; Excel reports.
    /// Reuses the existing core <see cref="PdfReportGenerator"/> and <see cref="ExcelReportGenerator"/>
    /// engines without duplicating document rendering logic.
    /// </summary>
    public class SPMigrationReportAdapter
    {
        private readonly SPMigrationReportGrouper _grouper;
        private readonly SPMigrationPdfReportBuilder _pdfReportBuilder;
        private readonly SPMigrationExcelReportBuilder _excelReportBuilder;

        public SPMigrationReportAdapter()
        {
            _grouper = new SPMigrationReportGrouper();
            _pdfReportBuilder = new SPMigrationPdfReportBuilder();
            _excelReportBuilder = new SPMigrationExcelReportBuilder();
        }

        /// <summary>
        /// Generates a developer-friendly grouped PDF Migration Report for SharePoint SE readiness.
        /// </summary>
        public void ExportPdfReport(SPMigrationAnalysisResult migrationResult, string outputPath, IProgress<int> progress = null)
        {
            if (migrationResult == null) throw new ArgumentNullException(nameof(migrationResult));

            var groupedModel = _grouper.BuildGroupedReport(migrationResult, progress);
            _pdfReportBuilder.GeneratePdf(groupedModel, outputPath, progress);
        }

        /// <summary>
        /// Generates a structured Excel Migration Report for SharePoint SE readiness across 9 dedicated sheets.
        /// </summary>
        public void ExportExcelReport(SPMigrationAnalysisResult migrationResult, string outputPath, IProgress<int> progress = null)
        {
            if (migrationResult == null) throw new ArgumentNullException(nameof(migrationResult));

            var groupedModel = _grouper.BuildGroupedReport(migrationResult, progress);
            _excelReportBuilder.GenerateExcel(groupedModel, outputPath, progress);
        }

        /// <summary>
        /// Adapts <see cref="SPMigrationAnalysisResult"/> into a standard <see cref="ScanResult"/>
        /// expected by core report generators.
        /// </summary>
        private ScanResult AdaptToScanResult(SPMigrationAnalysisResult migrationResult)
        {
            var summary = new ScanSummary
            {
                TotalProjects = migrationResult.TotalProjects,
                TotalFilesScanned = migrationResult.TotalFilesScanned,
                TotalIssuesFound = migrationResult.TotalViolations,
                OverallGrade = migrationResult.Grade,
                OverallScore = migrationResult.ScorePercentage,
                SecurityIssues = migrationResult.CriticalCount + migrationResult.HighCount,
                PerformanceIssues = migrationResult.MediumCount,
                ComplexityIssues = migrationResult.LowCount,
                CSharpFiles = migrationResult.CSharpFiles,
                AspxFiles = migrationResult.AspxFiles,
                JavaScriptFiles = migrationResult.JavaScriptFiles,
                CssFiles = migrationResult.CssFiles,
                ConfigFiles = migrationResult.ConfigFiles,
                XmlFiles = migrationResult.XmlFiles
            };

            var score = new QualityScore
            {
                OverallScore = migrationResult.ScorePercentage
            };

            var projects = migrationResult.Projects ?? new List<ProjectModel>();

            var solution = new SolutionModel
            {
                SolutionName = "SharePoint 2016 to SE Migration Audit",
                SolutionPath = "SharePoint Solution Workspace",
                Projects = projects
            };

            return new ScanResult
            {
                Solution = solution,
                Issues = migrationResult.Issues ?? new List<CodeIssue>(),
                Errors = new List<ScanError>(),
                Summary = summary,
                Score = score,
                ScanDuration = TimeSpan.FromSeconds(5),
                ScanDate = DateTime.Now,
                RuleTelemetry = migrationResult.RuleTelemetry ?? new List<RuleExecutionTelemetry>()
            };
        }
    }
}
