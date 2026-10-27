using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using ScanSharp.Core.Scanner;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ScanSharp.Tests.Report
{
    public class Phase3GroupedReportTests
    {
        [Fact]
        public void Test1_MultipleOccurrencesOfSameRule_GroupedIntoOneLogicalGroupWithAllLocations()
        {
            var issues = new List<CodeIssue>();
            for (int i = 1; i <= 100; i++)
            {
                issues.Add(new CodeIssue
                {
                    RuleId = "SPM053",
                    Title = "Hardcoded /_layouts/15/ Legacy Asset URLs",
                    FindingSubtype = "",
                    FilePath = $@"E:\Projects\App\Folder\File{i}.aspx",
                    FileName = $"File{i}.aspx",
                    LineNumber = i,
                    Severity = Severity.Low,
                    Confidence = "Review"
                });
            }

            var analysis = new SPMigrationAnalysisResult { Issues = issues, TotalFilesScanned = 100, TotalLOCScanned = 5000 };
            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            Assert.Single(report.Groups);
            Assert.Equal("SPM053", report.Groups[0].RuleId);
            Assert.Equal(100, report.Groups[0].Occurrences.Count);
            Assert.Equal(100, report.Groups[0].TotalRawFindingsCount);
            Assert.Equal(100, report.DetailedFindingsCount);
        }

        [Fact]
        public void Test2_SPM010_Subtypes_FormSeparateRemediationGroups()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM010", FindingSubtype = "AmbientContextLeak", Severity = Severity.Critical, Confidence = "Confirmed", FilePath = "Repo.cs", LineNumber = 10 },
                new CodeIssue { RuleId = "SPM010", FindingSubtype = "ElevationReview", Severity = Severity.Critical, Confidence = "Review", FilePath = "Repo.cs", LineNumber = 25 },
                new CodeIssue { RuleId = "SPM010", FindingSubtype = "AmbiguousElevation", Severity = Severity.Critical, Confidence = "Potential", FilePath = "Repo.cs", LineNumber = 40 }
            };

            var analysis = new SPMigrationAnalysisResult { Issues = issues, TotalFilesScanned = 1, TotalLOCScanned = 500 };
            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            Assert.Equal(3, report.Groups.Count);
            Assert.Contains(report.Groups, g => g.FindingSubtype == "AmbientContextLeak");
            Assert.Contains(report.Groups, g => g.FindingSubtype == "ElevationReview");
            Assert.Contains(report.Groups, g => g.FindingSubtype == "AmbiguousElevation");
        }

        [Fact]
        public void Test3_SPM030_Subtypes_FormSeparateRemediationGroups()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM030", FindingSubtype = "SPSiteUndisposed", Severity = Severity.Critical, Confidence = "High", FilePath = "Repo.cs", LineNumber = 12 },
                new CodeIssue { RuleId = "SPM030", FindingSubtype = "SPWebUndisposed", Severity = Severity.Critical, Confidence = "High", FilePath = "Repo.cs", LineNumber = 18 },
                new CodeIssue { RuleId = "SPM030", FindingSubtype = "FactoryReturnReview", Severity = Severity.Low, Confidence = "Review", FilePath = "Repo.cs", LineNumber = 30 }
            };

            var analysis = new SPMigrationAnalysisResult { Issues = issues, TotalFilesScanned = 1, TotalLOCScanned = 500 };
            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            Assert.Equal(3, report.Groups.Count);
            Assert.Contains(report.Groups, g => g.FindingSubtype == "SPSiteUndisposed");
            Assert.Contains(report.Groups, g => g.FindingSubtype == "SPWebUndisposed");
            Assert.Contains(report.Groups, g => g.FindingSubtype == "FactoryReturnReview");
        }

        [Fact]
        public void Test4_ExactDuplicates_DeduplicatedWhilePreservingTotalCount()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM012", FindingSubtype = "DynamicCamlConstruction", FilePath = @"E:\App\Repo.cs", MethodName = "GetItems", LineNumber = 50, Severity = Severity.High },
                new CodeIssue { RuleId = "SPM012", FindingSubtype = "DynamicCamlConstruction", FilePath = @"E:\App\Repo.cs", MethodName = "GetItems", LineNumber = 50, Severity = Severity.High } // Duplicate
            };

            var analysis = new SPMigrationAnalysisResult { Issues = issues, TotalFilesScanned = 1, TotalLOCScanned = 200 };
            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            Assert.Single(report.DetailedOccurrences);
            Assert.Equal(2, report.DetailedOccurrences[0].DuplicateCount);
            Assert.Equal(2, report.RawScannerFindingsCount);
            Assert.Equal(2, report.DetailedFindingsCount);
        }

        [Fact]
        public void Test5_RelatedFindings_AtSameLocation_PreservedAndCrossReferenced()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM012", FindingSubtype = "DynamicCamlConstruction", FilePath = @"E:\App\RepositoryHelper.cs", MethodName = "DeleteListItem", LineNumber = 790, Severity = Severity.High },
                new CodeIssue { RuleId = "SPM032", FindingSubtype = "ScopedCamlQuery", FilePath = @"E:\App\RepositoryHelper.cs", MethodName = "DeleteListItem", LineNumber = 790, Severity = Severity.High }
            };

            var analysis = new SPMigrationAnalysisResult { Issues = issues, TotalFilesScanned = 1, TotalLOCScanned = 1000 };
            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            Assert.Equal(2, report.DetailedOccurrences.Count);
            var spm012 = report.DetailedOccurrences.First(o => o.RuleId == "SPM012");
            var spm032 = report.DetailedOccurrences.First(o => o.RuleId == "SPM032");

            Assert.Contains("SPM032", spm012.RelatedFindings);
            Assert.Contains("SPM012", spm032.RelatedFindings);
        }

        [Fact]
        public void Test6_GroupCount_Equals_OccurrenceCount()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM010", FindingSubtype = "ElevationReview", FilePath = "A.cs", LineNumber = 10 },
                new CodeIssue { RuleId = "SPM010", FindingSubtype = "ElevationReview", FilePath = "B.cs", LineNumber = 20 },
                new CodeIssue { RuleId = "SPM030", FindingSubtype = "SPSiteUndisposed", FilePath = "C.cs", LineNumber = 30 }
            };

            var analysis = new SPMigrationAnalysisResult { Issues = issues, TotalFilesScanned = 3, TotalLOCScanned = 1000 };
            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            int sumGroupOccurrences = report.Groups.Sum(g => g.Occurrences.Sum(o => o.DuplicateCount));
            Assert.Equal(report.RawScannerFindingsCount, sumGroupOccurrences);
            Assert.Equal(report.DetailedFindingsCount, sumGroupOccurrences);
        }

        [Fact]
        public void Test7_ProjectSummary_Equals_DetailedFindings()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM010", FilePath = @"E:\App\PW.SafetyBoard.Core\A.cs", LineNumber = 10 },
                new CodeIssue { RuleId = "SPM020", FilePath = @"E:\App\PW.SafetyBoard.Repository\B.cs", LineNumber = 20 },
                new CodeIssue { RuleId = "SPM030", FilePath = @"E:\App\PW.SafetyBoard.Repository\C.cs", LineNumber = 30 }
            };

            var analysis = new SPMigrationAnalysisResult { Issues = issues, TotalFilesScanned = 3, TotalLOCScanned = 1000 };
            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            int projectTotal = report.ProjectSummaries.Sum(p => p.TotalFindings);
            Assert.Equal(report.DetailedFindingsCount, projectTotal);
        }

        [Fact]
        public void Test8_FileSummary_Equals_DetailedFindings()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM010", FilePath = @"E:\App\PW.SafetyBoard.Core\A.cs", LineNumber = 10 },
                new CodeIssue { RuleId = "SPM012", FilePath = @"E:\App\PW.SafetyBoard.Core\A.cs", LineNumber = 15 },
                new CodeIssue { RuleId = "SPM030", FilePath = @"E:\App\PW.SafetyBoard.Repository\B.cs", LineNumber = 20 }
            };

            var analysis = new SPMigrationAnalysisResult { Issues = issues, TotalFilesScanned = 2, TotalLOCScanned = 800 };
            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            int fileTotal = report.FileSummaries.Sum(f => f.TotalFindings);
            Assert.Equal(report.DetailedFindingsCount, fileTotal);
        }

        [Fact]
        public void Test9_PDF_And_Excel_Export_Generation_Succeeds_With_Full_Integrity()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM010", Title = "Elevation of Privilege", FindingSubtype = "AmbientContextLeak", Severity = Severity.Critical, Confidence = "Confirmed", FilePath = @"E:\App\Repo.cs", LineNumber = 10, OperationalImpact = "Security Risk" },
                new CodeIssue { RuleId = "SPM030", Title = "Unmanaged SPSite Memory Leak", FindingSubtype = "SPSiteUndisposed", Severity = Severity.Critical, Confidence = "High", FilePath = @"E:\App\Repo.cs", LineNumber = 20, OperationalImpact = "Modernization" },
                new CodeIssue { RuleId = "SPM012", Title = "Potential CAML Injection", FindingSubtype = "DynamicCamlConstruction", Severity = Severity.High, Confidence = "Potential", FilePath = @"E:\App\Repo.cs", LineNumber = 30, OperationalImpact = "Security Risk" },
                new CodeIssue { RuleId = "SPM053", Title = "Hardcoded Layouts URLs", FindingSubtype = "", Severity = Severity.Low, Confidence = "Review", FilePath = @"E:\App\Page.aspx", LineNumber = 40, OperationalImpact = "Modernization" }
            };

            var analysis = new SPMigrationScoreEngine().Calculate(issues, totalFilesScanned: 2, totalLOCScanned: 500);

            string tempDir = Path.Combine(Path.GetTempPath(), "ScanSharp_TestReports_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            string pdfPath = Path.Combine(tempDir, "TestMigrationReport.pdf");
            string xlsPath = Path.Combine(tempDir, "TestMigrationReport.xlsx");

            var adapter = new SPMigrationReportAdapter();
            adapter.ExportPdfReport(analysis, pdfPath);
            adapter.ExportExcelReport(analysis, xlsPath);

            Assert.True(File.Exists(pdfPath));
            Assert.True(new FileInfo(pdfPath).Length > 1000);

            Assert.True(File.Exists(xlsPath));
            Assert.True(new FileInfo(xlsPath).Length > 1000);

            // Cleanup
            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public async Task Test10_SafetyBoard2016_FullGroupedReportValidation()
        {
            string targetAppRoot = @"E:\Projects\SafetyBoard2016";
            if (!Directory.Exists(targetAppRoot)) return;

            var scanner = ScannerFactory.CreateSharePointMigrationScanner();
            var scanResult = await scanner.ScanSharePointSolutionAsync(targetAppRoot);

            Assert.NotNull(scanResult);
            Assert.Equal(5, scanResult.TotalProjects);
            Assert.Equal(470, scanResult.TotalFilesScanned);

            var grouper = new SPMigrationReportGrouper();
            var groupedModel = grouper.BuildGroupedReport(scanResult);

            Assert.True(groupedModel.IsCountReconciled);
            Assert.Equal(scanResult.TotalViolations, groupedModel.RawScannerFindingsCount);
            Assert.Equal(scanResult.TotalViolations, groupedModel.DetailedFindingsCount);

            string outDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "artifacts", "reports");
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

            string pdfPath = Path.Combine(outDir, "SafetyBoard2016_SharePoint_SE_Migration_Report.pdf");
            string xlsPath = Path.Combine(outDir, "SafetyBoard2016_SharePoint_SE_Migration_Report.xlsx");

            var adapter = new SPMigrationReportAdapter();
            adapter.ExportPdfReport(scanResult, pdfPath);
            adapter.ExportExcelReport(scanResult, xlsPath);

            Assert.True(File.Exists(pdfPath));
            Assert.True(new FileInfo(pdfPath).Length > 5000);

            Assert.True(File.Exists(xlsPath));
            Assert.True(new FileInfo(xlsPath).Length > 5000);

            // Read PDF Page count
            int pageCount = 0;
            using (var reader = new iTextSharp.text.pdf.PdfReader(pdfPath))
            {
                pageCount = reader.NumberOfPages;
            }

            var exportMetrics = new
            {
                PdfPageCount = pageCount,
                PdfFileSizeBytes = new FileInfo(pdfPath).Length,
                XlsFileSizeBytes = new FileInfo(xlsPath).Length,
                TotalRawScannerFindings = groupedModel.RawScannerFindingsCount,
                TotalDetailedFindings = groupedModel.DetailedFindingsCount,
                TotalRemediationGroups = groupedModel.TotalGroupsCount,
                TotalUniqueLocations = groupedModel.DetailedOccurrences.Count,
                TotalDeduplicatedExactDuplicates = groupedModel.TotalDeduplicatedCount,
                IsCountReconciled = groupedModel.IsCountReconciled,
                ScorePercentage = scanResult.ScorePercentage,
                Grade = scanResult.Grade,
                MigrationBlockers = scanResult.MigrationBlockerCount,
                ConfirmedSecurityFindings = scanResult.ConfirmedSecurityCount,
                HighRiskFindings = scanResult.HighRiskCount,
                PotentialFindings = scanResult.PotentialCount,
                ReviewFindings = scanResult.ReviewCount,
                ModernizationFindings = scanResult.ModernizationCount,
                TotalEstimatedEffortHours = scanResult.TotalEstimatedEffortHours,
                Groups = groupedModel.Groups.Select(g => new
                {
                    g.GroupId,
                    g.RuleId,
                    g.RuleTitle,
                    g.FindingSubtype,
                    Priority = g.Priority.ToString(),
                    Severity = g.Severity.ToString(),
                    Confidence = g.PrimaryConfidence,
                    TotalRawFindings = g.TotalRawFindingsCount,
                    UniqueLocations = g.Occurrences.Count,
                    AffectedFiles = g.AffectedFileCount,
                    AffectedProjects = g.AffectedProjectCount,
                    g.RootCause,
                    g.WhyItMatters,
                    g.RecommendedFix
                }).ToList(),
                Projects = groupedModel.ProjectSummaries.Select(p => new
                {
                    p.ProjectName,
                    p.TotalFindings,
                    p.ConfirmedFindings,
                    p.HighConfidenceFindings,
                    p.PotentialFindings,
                    p.ReviewFindings,
                    p.ModernizationFindings,
                    p.AffectedFilesCount,
                    p.EstimatedEffortHours,
                    TopRules = string.Join(", ", p.TopAffectedRules)
                }).ToList()
            };

            string jsonPath = Path.Combine(outDir, "SafetyBoard2016_Phase3_Report_Metrics.json");
            File.WriteAllText(jsonPath, Newtonsoft.Json.JsonConvert.SerializeObject(exportMetrics, Newtonsoft.Json.Formatting.Indented));
        }
    }
}
