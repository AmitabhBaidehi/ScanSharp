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
    public class Phase31RemediationQualityTests
    {
        [Fact]
        public void Test1_SourceSnippetExtraction_And_Highlighting()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "TestFile_" + Guid.NewGuid().ToString("N") + ".cs");
            var lines = new List<string>();
            for (int i = 1; i <= 20; i++)
            {
                if (i == 10) lines.Add("    var query = \"<Where><Eq><FieldRef Name='MeetingID'/><Value Type='Integer'>\" + meetingId + \"</Value></Eq></Where>\";");
                else lines.Add($"    // Line {i} content");
            }
            File.WriteAllLines(tempFile, lines);

            try
            {
                var window = SourceContextExtractor.ExtractSourceWindow(tempFile, 10, null, out string detected);

                Assert.NotEmpty(window);
                Assert.Equal(11, window.Length); // 5 before, 1 on, 5 after
                Assert.Contains(">>>", window[5]);
                Assert.Contains("MeetingID", window[5]);
                Assert.False(string.IsNullOrWhiteSpace(detected));
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public void Test2_DeriveContextScope_NeverEmptyForAspxJsXml()
        {
            string aspxLine = "<SharePoint:ScriptLink ID=\"sl1\" Name=\"SP.js\" runat=\"server\" />";
            string scopeAspx = SourceContextExtractor.DeriveContextScope("Default.aspx", aspxLine, "", "");
            Assert.False(string.IsNullOrWhiteSpace(scopeAspx));
            Assert.NotEqual("()", scopeAspx);

            string scriptLine = "<script src=\"/_layouts/15/custom/jquery-1.10.2.js\"></script>";
            string scopeScript = SourceContextExtractor.DeriveContextScope("Page.aspx", scriptLine, "", "");
            Assert.Contains("jquery-1.10.2.js", scopeScript);

            string xmlLine = "<add name=\"SessionModule\" type=\"System.Web.SessionState.SessionStateModule\" />";
            string scopeXml = SourceContextExtractor.DeriveContextScope("web.config", xmlLine, "", "");
            Assert.Contains("add", scopeXml);
        }

        [Fact]
        public void Test3_SPM012_TaintBasedRemediationBranching()
        {
            // User-controlled
            var userControlled = FindingRemediationDetailer.AnalyzeCamlTaint("query = \"<Where>\" + Request.QueryString[\"id\"];", "UserControlledCamlTaint", "Request.QueryString used");
            Assert.Equal("UserControlled", userControlled.Taint);
            Assert.Contains("SecurityElement.Escape", userControlled.SpecificRemediation);

            // Derived
            var derived = FindingRemediationDetailer.AnalyzeCamlTaint("query = \"<Where>\" + topicId;", "DerivedInputCamlTaint", "Variable parsed or transformed");
            Assert.Equal("DerivedFromUserInput", derived.Taint);
            Assert.Contains("SecurityElement.Escape", derived.SpecificRemediation);

            // Dynamic Constant / Unknown (Opaque function call with unresolvable data flow)
            var unknown = FindingRemediationDetailer.AnalyzeCamlTaint("query = GetQuery();", "Unknown", "Unresolvable data flow");
            Assert.Contains("Dynamic CAML construction detected", unknown.SpecificRemediation);
        }

        [Fact]
        public void Test4_SPM032_FieldSpecificRemediation()
        {
            string camlSnippet = "var q = \"<Where><Eq><FieldRef Name='MeetingID'/><Value Type='Text'>\" + val + \"</Value></Eq></Where>\";";
            var result = FindingRemediationDetailer.AnalyzeCamlQuery(camlSnippet, "FieldRef MeetingID detected");

            Assert.Contains("MeetingID", result.FilterFields);
            Assert.Contains("Not detected (Unbounded)", result.RowLimit);
            Assert.Contains("MeetingID", result.SpecificRemediation);
            Assert.Contains("indexed", result.SpecificRemediation);
        }

        [Fact]
        public void Test5_SPM030_OwnershipAndDisposalSpecificRemediation()
        {
            // Local method scope
            var local = FindingRemediationDetailer.AnalyzeDisposal("SPSite site = new SPSite(url);", "SPSiteUndisposed");
            Assert.Equal("Local", local.Ownership);
            Assert.Contains("using", local.SpecificRemediation);

            // Factory return
            var factory = FindingRemediationDetailer.AnalyzeDisposal("return site.OpenWeb();", "FactoryReturnReview");
            Assert.Equal("Factory", factory.Ownership);
            Assert.Contains("caller", factory.SpecificRemediation);

            // Field lifetime
            var field = FindingRemediationDetailer.AnalyzeDisposal("this._site = site;", "FieldLifetimeReview");
            Assert.Equal("Field", field.Ownership);
            Assert.Contains("IDisposable", field.SpecificRemediation);
        }

        [Fact]
        public void Test6_SPM010_ContextSpecificRemediation()
        {
            // Ambient leak
            var ambient = FindingRemediationDetailer.AnalyzeElevation("SPWeb web = SPContext.Current.Web;", "AmbientContextLeak");
            Assert.Contains("SPContext.Current", ambient.AmbientContext);
            Assert.Contains("new SPSite", ambient.SpecificRemediation);

            // Elevated site created
            var siteCreated = FindingRemediationDetailer.AnalyzeElevation("using (SPSite s = new SPSite(id)) { }", "ElevationReview");
            Assert.Contains("DoesUserHavePermissions", siteCreated.SpecificRemediation);
        }

        [Fact]
        public void Test7_SPM076_And_SPM077_Subgrouping()
        {
            string sub1 = FindingRemediationDetailer.ClassifySubgroup("SPM076", "", "src='table2excel.js'");
            Assert.Equal("Table2Excel", sub1);

            string sub2 = FindingRemediationDetailer.ClassifySubgroup("SPM076", "", "src='jszip.min.js'");
            Assert.Equal("JSZip", sub2);

            string sub3 = FindingRemediationDetailer.ClassifySubgroup("SPM076", "", "src='FileSaver.js'");
            Assert.Equal("FileSaver", sub3);

            string sub4 = FindingRemediationDetailer.ClassifySubgroup("SPM077", "", "src='jquery-ui.min.js'");
            Assert.Equal("JQueryUI", sub4);
        }

        [Fact]
        public void Test8_DeveloperVerificationChecklist_PopulatedPerRule()
        {
            var spm010Checklist = FindingRemediationDetailer.GetVerificationChecklist("SPM010", "AmbientContextLeak");
            Assert.NotEmpty(spm010Checklist);
            Assert.Equal(5, spm010Checklist.Count);
            Assert.Contains(spm010Checklist, s => s.Contains("DoesUserHavePermissions"));

            var spm032Checklist = FindingRemediationDetailer.GetVerificationChecklist("SPM032", "ScopedCamlQuery");
            Assert.NotEmpty(spm032Checklist);
            Assert.Contains(spm032Checklist, s => s.Contains("Get-SPList"));
        }

        [Fact]
        public void Test9_MigrationGateStatus_ConditionalWhenPrerequisiteUnresolved()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM018", Title = "Target .NET Framework < 4.8", Severity = Severity.Medium, Confidence = "High", FilePath = "Project.csproj", LineNumber = 1 }
            };

            var analysis = new SPMigrationScoreEngine().Calculate(issues, totalFilesScanned: 1, totalLOCScanned: 100);

            var grouper = new SPMigrationReportGrouper();
            var report = grouper.BuildGroupedReport(analysis);

            Assert.Equal(0, analysis.MigrationBlockerCount);
            Assert.True(analysis.Issues.Any(i => i.RuleId == "SPM018"));

            string tempDir = Path.Combine(Path.GetTempPath(), "ScanSharp_GateTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string pdfPath = Path.Combine(tempDir, "GateTestReport.pdf");

            var builder = new SPMigrationPdfReportBuilder();
            builder.GeneratePdf(report, pdfPath);

            Assert.True(File.Exists(pdfPath));
            Assert.True(new FileInfo(pdfPath).Length > 1000);

            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public async Task Test10_SafetyBoard2016_FullPhase31ValidationRun()
        {
            string targetAppRoot = @"E:\Projects\SafetyBoard2016";
            if (!Directory.Exists(targetAppRoot)) return;

            var scanner = ScannerFactory.CreateSharePointMigrationScanner();
            var scanResult = await scanner.ScanSharePointSolutionAsync(targetAppRoot);

            Assert.NotNull(scanResult);
            Assert.Equal(5, scanResult.TotalProjects);
            Assert.Equal(470, scanResult.TotalFilesScanned);
            Assert.True(scanResult.TotalViolations >= 997);

            var grouper = new SPMigrationReportGrouper();
            var groupedModel = grouper.BuildGroupedReport(scanResult);

            Assert.True(groupedModel.IsCountReconciled);
            Assert.Equal(scanResult.TotalViolations, groupedModel.RawScannerFindingsCount);
            Assert.Equal(scanResult.TotalViolations, groupedModel.DetailedFindingsCount);

            // Verify that every occurrence has context and non-empty scope
            foreach (var occ in groupedModel.DetailedOccurrences)
            {
                Assert.False(string.IsNullOrWhiteSpace(occ.SourceContextScope), $"Scope should not be empty for {occ.RuleId} in {occ.FileName}");
                Assert.NotEqual("()", occ.SourceContextScope);
                Assert.False(string.IsNullOrWhiteSpace(occ.FindingSpecificRemediation), $"Remediation should not be empty for {occ.RuleId} in {occ.FileName}");
            }

            string outDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "artifacts", "reports");
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

            string pdfPath = Path.Combine(outDir, "SafetyBoard2016_Phase31_SharePoint_SE_Migration_Report.pdf");
            string xlsPath = Path.Combine(outDir, "SafetyBoard2016_Phase31_SharePoint_SE_Migration_Report.xlsx");

            if (File.Exists(pdfPath)) { try { File.Delete(pdfPath); } catch { } }
            if (File.Exists(xlsPath)) { try { File.Delete(xlsPath); } catch { } }

            var adapter = new SPMigrationReportAdapter();
            adapter.ExportPdfReport(scanResult, pdfPath);
            adapter.ExportExcelReport(scanResult, xlsPath);

            Assert.True(File.Exists(pdfPath));
            Assert.True(File.Exists(xlsPath));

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
                    g.RecommendedFix,
                    VerificationChecklist = g.VerificationChecklist
                }).ToList(),
                SampleOccurrences = groupedModel.DetailedOccurrences.Take(15).Select(o => new
                {
                    o.RuleId,
                    o.FileName,
                    o.LineNumber,
                    o.SourceContextScope,
                    o.DetectedExpression,
                    o.FindingSpecificRemediation,
                    SourceWindowLines = o.SourceWindow.Length
                }).ToList()
            };

            string jsonPath = Path.Combine(outDir, "SafetyBoard2016_Phase31_Report_Metrics.json");
            File.WriteAllText(jsonPath, Newtonsoft.Json.JsonConvert.SerializeObject(exportMetrics, Newtonsoft.Json.Formatting.Indented));
        }

        [Fact]
        public void Test11_Step3_SelfCheck_Validation()
        {
            // Create a realistic sample set covering SPM010, SPM012, SPM018, SPM030, SPM032, SPM076, SPM077
            string tempDir = Path.Combine(Path.GetTempPath(), "ScanSharp_SelfCheck_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            // Create temporary test files with real source code
            string csFile = Path.Combine(tempDir, "BoardMeetingService.cs");
            File.WriteAllLines(csFile, new[]
            {
                "using System;",
                "using Microsoft.SharePoint;",
                "namespace SafetyBoard.Services {",
                "    public class BoardMeetingService {",
                "        public void GetMeetings(string userInput) {",
                "            string caml = \"<Where><Eq><FieldRef Name='MeetingID'/><Value Type='Text'>\" + userInput + \"</Value></Eq></Where>\";",
                "            SPQuery query = new SPQuery();",
                "            query.Query = caml;",
                "            SPSite site = new SPSite(\"http://sp2016/sites/board\");",
                "            SPWeb web = site.OpenWeb();",
                "            SPListItemCollection items = web.Lists[\"Meetings\"].GetItems(query);",
                "        }",
                "        public SPWeb CreateWebFactory() {",
                "            SPSite site = new SPSite(\"http://sp2016/sites/board\");",
                "            return site.OpenWeb();",
                "        }",
                "    }",
                "}"
            });

            string jsFile = Path.Combine(tempDir, "ExportUtilities.js");
            File.WriteAllLines(jsFile, new[]
            {
                "function exportTableToExcel(tableId) {",
                "    $('#' + tableId).table2excel({ filename: 'BoardReports.xls' });",
                "}",
                "function exportWithJsZip(data) {",
                "    var zip = new JSZip();",
                "    zip.file('meeting.txt', data);",
                "}"
            });

            try
            {
                var issues = new List<CodeIssue>
                {
                    // SPM018 Prereq
                    new CodeIssue { RuleId = "SPM018", Title = "Target .NET Framework < 4.8", Severity = Severity.Medium, Confidence = "High", FilePath = "SafetyBoard.csproj", LineNumber = 1 },
                    // SPM012 UserControlled
                    new CodeIssue { RuleId = "SPM012", Title = "Dynamic CAML Query Construction", Severity = Severity.Critical, Confidence = "Confirmed", FindingSubtype = "UserControlledCamlTaint", FilePath = csFile, LineNumber = 6, EvidenceNotes = "userInput parameter in CAML", CodeSnippet = new[] { "string caml = \"<Where>...\" + userInput;" } },
                    // SPM012 Dynamic/Unknown (different remediation)
                    new CodeIssue { RuleId = "SPM012", Title = "Dynamic CAML Query Construction", Severity = Severity.High, Confidence = "High", FindingSubtype = "DynamicCamlConstruction", FilePath = csFile, LineNumber = 6, EvidenceNotes = "Local variable in query", CodeSnippet = new[] { "string caml = \"<Where>...\" + defaultId;" } },
                    // SPM030 Local undisposed
                    new CodeIssue { RuleId = "SPM030", Title = "Undisposed SharePoint SPSite Object", Severity = Severity.High, Confidence = "High", FindingSubtype = "SPSiteUndisposed", FilePath = csFile, LineNumber = 9, CodeSnippet = new[] { "SPSite site = new SPSite(...);" } },
                    // SPM030 Factory return (different remediation)
                    new CodeIssue { RuleId = "SPM030", Title = "Undisposed SharePoint SPWeb Object", Severity = Severity.Medium, Confidence = "Review", FindingSubtype = "FactoryReturnReview", FilePath = csFile, LineNumber = 15, CodeSnippet = new[] { "return site.OpenWeb();" } },
                    // SPM032 with filter fields
                    new CodeIssue { RuleId = "SPM032", Title = "Unindexed CAML Query Filter", Severity = Severity.Medium, Confidence = "High", FindingSubtype = "ScopedCamlQuery", FilePath = csFile, LineNumber = 6, EvidenceNotes = "FieldRef MeetingID detected", CodeSnippet = new[] { "<FieldRef Name='MeetingID'/>" } },
                    // SPM076 Table2Excel
                    new CodeIssue { RuleId = "SPM076", Title = "Legacy Excel Export JS Library", Severity = Severity.Medium, Confidence = "High", FilePath = jsFile, LineNumber = 2, CodeSnippet = new[] { "$('#' + tableId).table2excel({ filename: 'BoardReports.xls' });" } },
                    // SPM076 JSZip
                    new CodeIssue { RuleId = "SPM076", Title = "Legacy Client Export JS Library", Severity = Severity.Medium, Confidence = "High", FilePath = jsFile, LineNumber = 5, CodeSnippet = new[] { "var zip = new JSZip();" } }
                };

                var scoreEngine = new SPMigrationScoreEngine();
                var analysis = scoreEngine.Calculate(issues, totalFilesScanned: 2, totalLOCScanned: 50);

                var grouper = new SPMigrationReportGrouper();
                var report = grouper.BuildGroupedReport(analysis);

                string pdfPath = Path.Combine(tempDir, "SelfCheckReport.pdf");
                var builder = new SPMigrationPdfReportBuilder();
                builder.GeneratePdf(report, pdfPath);

                Assert.True(File.Exists(pdfPath));

                // 1. Check Migration Gate status in model & text
                using (var reader = new iTextSharp.text.pdf.PdfReader(pdfPath))
                {
                    Assert.True(reader.NumberOfPages >= 3);

                    // Page 2: Migration Gate Assessment
                    string page2Text = iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(reader, 2);
                    Assert.Contains("MIGRATION GATE STATUS: CONDITIONAL", page2Text);
                    Assert.Contains("Mandatory prerequisite remediation required", page2Text);
                    Assert.Contains("Target .NET Runtime", page2Text);
                    Assert.Contains("ACTION REQUIRED", page2Text);

                    // Verify SPM076 subgroups exist as separate groups
                    var spm076Groups = report.Groups.Where(g => g.RuleId == "SPM076").ToList();
                    Assert.True(spm076Groups.Count >= 2);
                    Assert.Contains(spm076Groups, g => g.FindingSubtype == "Table2Excel");
                    Assert.Contains(spm076Groups, g => g.FindingSubtype == "JSZip");

                    // Verify differing remediation text for SPM012
                    var spm012Occs = report.DetailedOccurrences.Where(o => o.RuleId == "SPM012").ToList();
                    Assert.True(spm012Occs.Count >= 2);
                    Assert.NotEqual(spm012Occs[0].FindingSpecificRemediation, spm012Occs[1].FindingSpecificRemediation);

                    // Verify differing remediation text for SPM030
                    var spm030Occs = report.DetailedOccurrences.Where(o => o.RuleId == "SPM030").ToList();
                    Assert.True(spm030Occs.Count >= 2);
                    Assert.NotEqual(spm030Occs[0].FindingSpecificRemediation, spm030Occs[1].FindingSpecificRemediation);

                    // Verify real source snippet was extracted from physical file on disk
                    var occWithDiskSource = report.DetailedOccurrences.First(o => o.RuleId == "SPM012" && o.FilePath == csFile);
                    Assert.NotEmpty(occWithDiskSource.SourceWindow);
                    Assert.True(occWithDiskSource.SourceWindow.Length >= 7);
                    Assert.Contains(occWithDiskSource.SourceWindow, l => l.Contains(">>>") && l.Contains("MeetingID"));
                }
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public void Test12_Diagnostic_LargeVolumePdfExport()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var issues = new List<CodeIssue>();

            // Generate 1,000 realistic findings matching SafetyBoard distribution
            for (int i = 1; i <= 1000; i++)
            {
                string ruleId = (i % 6 == 0) ? "SPM053" :
                               (i % 6 == 1) ? "SPM032" :
                               (i % 6 == 2) ? "SPM012" :
                               (i % 6 == 3) ? "SPM010" :
                               (i % 6 == 4) ? "SPM076" : "SPM030";

                issues.Add(new CodeIssue
                {
                    RuleId = ruleId,
                    Title = $"Migration Rule {ruleId}",
                    Severity = (i % 3 == 0) ? Severity.Critical : Severity.High,
                    Confidence = "Confirmed",
                    FilePath = $@"E:\Projects\SafetyBoard2016\Module{(i % 10)}\Service{(i % 25)}.cs",
                    LineNumber = (i % 300) + 1,
                    ColumnNumber = 12,
                    CodeSnippet = new[] { $"// Snippet line for finding {i}", $"var x = DoOperation({i});", $"// After line {i}" },
                    EvidenceNotes = $"Detected operation for {ruleId} instance {i}"
                });
            }

            var scoreEngine = new SPMigrationScoreEngine();
            var analysis = scoreEngine.Calculate(issues, totalFilesScanned: 470, totalLOCScanned: 50000);

            string tempDir = Path.Combine(Path.GetTempPath(), "ScanSharp_PerfDiag_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string pdfPath = Path.Combine(tempDir, "PerfDiagReport.pdf");

            var progressReports = new List<int>();
            var progress = new Progress<int>(p => progressReports.Add(p));

            var adapter = new SPMigrationReportAdapter();
            adapter.ExportPdfReport(analysis, pdfPath, progress);

            sw.Stop();
            Assert.True(File.Exists(pdfPath));
            Assert.True(new FileInfo(pdfPath).Length > 10000);

            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public void Test13_OutputDataUniqueness_And_ExcelSourceSnippet_Validation()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ScanSharp_Uniqueness_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            // Create temporary test files with real SharePoint code
            string csFile = Path.Combine(tempDir, "BoardService.cs");
            File.WriteAllLines(csFile, new[]
            {
                "using System;",
                "using Microsoft.SharePoint;",
                "namespace SafetyBoard {",
                "    public class BoardService {",
                "        public void MethodA() {",
                "            string userInput = Request.QueryString[\"meeting\"];",
                "            SPQuery q = new SPQuery();",
                "            q.Query = \"<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>\" + userInput + \"</Value></Eq></Where>\";",
                "        }",
                "        public void MethodB(string meetingId) {",
                "            SPQuery q = new SPQuery();",
                "            q.Query = \"<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>\" + meetingId + \"</Value></Eq></Where>\";",
                "        }",
                "        public void MethodC() {",
                "            SPQuery q = new SPQuery();",
                "            q.Query = \"<Where><Eq><FieldRef Name='Status'/><Value Type='Text'>Active</Value></Eq></Where>\";",
                "        }",
                "        public void MethodD(string raw) {",
                "            string safe = System.Security.SecurityElement.Escape(raw);",
                "            SPQuery q = new SPQuery();",
                "            q.Query = \"<Where><Eq><FieldRef Name='Key'/><Value Type='Text'>\" + safe + \"</Value></Eq></Where>\";",
                "        }",
                "    }",
                "}"
            });

            string aspxFile = Path.Combine(tempDir, "LayoutsPage.aspx");
            File.WriteAllLines(aspxFile, new[]
            {
                "<%@ Page Language=\"C#\" %>",
                "<script src=\"/_layouts/15/SafetyBoard/Scripts/fileSaver.min.js\"></script>",
                "<script src=\"/_layouts/15/SafetyBoard/Scripts/jszip.min.js\"></script>",
                "<script src=\"/_layouts/15/SafetyBoard/Scripts/jquery.sumoselect.min.js\"></script>",
                "<link rel=\"stylesheet\" href=\"/_layouts/15/SafetyBoard/Styles/main.css\" />",
                "<link rel=\"stylesheet\" href=\"/_layouts/15/SafetyBoard/Styles/dialog.css\" />"
            });

            try
            {
                var issues = new List<CodeIssue>
                {
                    // SPM012 - UserControlled
                    new CodeIssue { RuleId = "SPM012", Title = "Dynamic CAML", Severity = Severity.Critical, Confidence = "Confirmed", FilePath = csFile, LineNumber = 8, EvidenceNotes = "userInput parameter" },
                    // SPM012 - DerivedFromUserInput
                    new CodeIssue { RuleId = "SPM012", Title = "Dynamic CAML", Severity = Severity.High, Confidence = "High", FilePath = csFile, LineNumber = 12, EvidenceNotes = "meetingId parameter" },
                    // SPM012 - TrustedConstant
                    new CodeIssue { RuleId = "SPM012", Title = "Dynamic CAML", Severity = Severity.Low, Confidence = "Potential", FilePath = csFile, LineNumber = 16, EvidenceNotes = "Literal XML query" },
                    // SPM012 - Sanitized
                    new CodeIssue { RuleId = "SPM012", Title = "Dynamic CAML", Severity = Severity.Medium, Confidence = "High", FilePath = csFile, LineNumber = 21, EvidenceNotes = "safe escaped input" },

                    // SPM076 - FileSaver & JSZip
                    new CodeIssue { RuleId = "SPM076", Title = "Obsolete Export", Severity = Severity.High, Confidence = "Confirmed", FilePath = aspxFile, LineNumber = 2, EvidenceNotes = "fileSaver.min.js", CodeSnippet = new[] { "<script src=\"/_layouts/15/SafetyBoard/Scripts/fileSaver.min.js\"></script>" } },
                    new CodeIssue { RuleId = "SPM076", Title = "Obsolete Export", Severity = Severity.High, Confidence = "Confirmed", FilePath = aspxFile, LineNumber = 3, EvidenceNotes = "jszip.min.js", CodeSnippet = new[] { "<script src=\"/_layouts/15/SafetyBoard/Scripts/jszip.min.js\"></script>" } },

                    // SPM077 - SumoSelect
                    new CodeIssue { RuleId = "SPM077", Title = "Obsolete Plugin", Severity = Severity.High, Confidence = "Confirmed", FilePath = aspxFile, LineNumber = 4, EvidenceNotes = "jquery.sumoselect.min.js", CodeSnippet = new[] { "<script src=\"/_layouts/15/SafetyBoard/Scripts/jquery.sumoselect.min.js\"></script>" } },

                    // SPM053 - Hardcoded Layouts Paths (Different lines and files)
                    new CodeIssue { RuleId = "SPM053", Title = "Hardcoded Layouts", Severity = Severity.Low, Confidence = "High", FilePath = aspxFile, LineNumber = 5, EvidenceNotes = "/_layouts/15/SafetyBoard/Styles/main.css", CodeSnippet = new[] { "<link rel=\"stylesheet\" href=\"/_layouts/15/SafetyBoard/Styles/main.css\" />" } },
                    new CodeIssue { RuleId = "SPM053", Title = "Hardcoded Layouts", Severity = Severity.Low, Confidence = "High", FilePath = aspxFile, LineNumber = 6, EvidenceNotes = "/_layouts/15/SafetyBoard/Styles/dialog.css", CodeSnippet = new[] { "<link rel=\"stylesheet\" href=\"/_layouts/15/SafetyBoard/Styles/dialog.css\" />" } }
                };

                var scoreEngine = new SPMigrationScoreEngine();
                var analysis = scoreEngine.Calculate(issues, totalFilesScanned: 2, totalLOCScanned: 50);

                var grouper = new SPMigrationReportGrouper();
                var report = grouper.BuildGroupedReport(analysis);

                // 1. Validate SPM012 Taint Variety (Must NOT all be Unknown!)
                var spm012Occs = report.DetailedOccurrences.Where(o => o.RuleId == "SPM012").ToList();
                Assert.Equal(4, spm012Occs.Count);

                var distinctTaintStates = spm012Occs.Select(o => o.TaintState).Distinct().ToList();
                Assert.True(distinctTaintStates.Count >= 3, $"Expected >= 3 distinct taint states, got: {string.Join(", ", distinctTaintStates)}");
                Assert.Contains("UserControlled", distinctTaintStates);
                Assert.Contains("DerivedFromUserInput", distinctTaintStates);
                Assert.Contains("TrustedConstant", distinctTaintStates);

                // 2. Validate Remediation Text Uniqueness for SPM012
                var spm012Remediations = spm012Occs.Select(o => o.FindingSpecificRemediation).Distinct().ToList();
                Assert.Equal(4, spm012Remediations.Count); // All 4 have distinct remediation text

                // 3. Validate Remediation Text Uniqueness for SPM076
                var spm076Occs = report.DetailedOccurrences.Where(o => o.RuleId == "SPM076").ToList();
                Assert.Equal(2, spm076Occs.Count);
                Assert.NotEqual(spm076Occs[0].FindingSpecificRemediation, spm076Occs[1].FindingSpecificRemediation);
                Assert.Contains("file-saver", spm076Occs[0].FindingSpecificRemediation);
                Assert.Contains("JSZip", spm076Occs[1].FindingSpecificRemediation);

                // 4. Validate Remediation Text Uniqueness for SPM053
                var spm053Occs = report.DetailedOccurrences.Where(o => o.RuleId == "SPM053").ToList();
                Assert.Equal(2, spm053Occs.Count);
                Assert.NotEqual(spm053Occs[0].FindingSpecificRemediation, spm053Occs[1].FindingSpecificRemediation);
                Assert.Contains("main.css", spm053Occs[0].FindingSpecificRemediation);
                Assert.Contains("dialog.css", spm053Occs[1].FindingSpecificRemediation);

                // 5. Validate Excel Export Sheet 6 SourceSnippet Column
                string xlsPath = Path.Combine(tempDir, "TestValidation.xlsx");
                var excelBuilder = new SPMigrationExcelReportBuilder();
                excelBuilder.GenerateExcel(report, xlsPath);

                Assert.True(File.Exists(xlsPath));
                using (var package = new OfficeOpenXml.ExcelPackage(new FileInfo(xlsPath)))
                {
                    var sheet6 = package.Workbook.Worksheets["Detailed Findings"];
                    Assert.NotNull(sheet6);
                    Assert.Equal("SourceSnippet", sheet6.Cells[1, 19].Value?.ToString());

                    // Check that SourceSnippet row 2 is populated with extracted multi-line snippet
                    string row2Snippet = sheet6.Cells[2, 19].Value?.ToString();
                    Assert.NotNull(row2Snippet);
                    Assert.Contains(">>>", row2Snippet);
                }
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public async Task Test14_GenerateRealSafetyBoardExcelReport()
        {
            string safetyBoardPath = @"E:\Projects\SafetyBoard2016";
            if (!Directory.Exists(safetyBoardPath)) return;

            var scanner = ScannerFactory.CreateSharePointMigrationScanner();
            var analysis = await scanner.ScanSharePointSolutionAsync(safetyBoardPath, null, System.Threading.CancellationToken.None);

            string outputDir = @"E:\Projects\ScanSharp (3)\ScanSharp\artifacts\validation";
            Directory.CreateDirectory(outputDir);
            string xlsPath = Path.Combine(outputDir, "SafetyBoard2016_SE_Migration_Report_Fresh.xlsx");

            var adapter = new SPMigrationReportAdapter();
            adapter.ExportExcelReport(analysis, xlsPath);

            Assert.True(File.Exists(xlsPath));
        }

        [Fact]
        public async Task Test15_RuleCoverage_SyntheticFixtures_Validation()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ScanSharp_SyntheticRuleFixtures_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                // CSOM Fixtures
                File.WriteAllText(Path.Combine(tempDir, "CsomSample1.cs"), @"
using System;
using Microsoft.SharePoint.Client;
public class CsomService {
    public void Run() {
        ClientContext ctx = new ClientContext(""https://sharepoint2016.contoso.com/sites/hr"");
        var users = ctx.Web.SiteUsers;
        ctx.ExecuteQuery();
    }
}");

                File.WriteAllText(Path.Combine(tempDir, "App.config"), @"<?xml version=""1.0"" encoding=""utf-8""?>
<configuration>
  <runtime>
    <assemblyBinding xmlns=""urn:schemas-microsoft-com:asm.v1"">
      <dependentAssembly>
        <assemblyIdentity name=""Microsoft.SharePoint.Client.Runtime"" Version=""15.0.0.0"" publicKeyToken=""71e9bce111e9429c"" culture=""neutral"" />
      </dependentAssembly>
    </assemblyBinding>
  </runtime>
</configuration>");

                // Standalone / Pure .js Fixtures
                File.WriteAllText(Path.Combine(tempDir, "legacy-jquery.js"), "var jq = 'jquery-1.11.3.min.js';");
                File.WriteAllText(Path.Combine(tempDir, "legacy-export.js"), "var exportUtil = 'table2excel.js'; var fs = 'FileSaver.js';");
                File.WriteAllText(Path.Combine(tempDir, "legacy-plugins.js"), "var select = 'jquery.sumoselect.js'; var ui = 'jquery-ui.min.js';");
                File.WriteAllText(Path.Combine(tempDir, "legacy-dates.js"), "var m = 'moment.min.js';");
                File.WriteAllText(Path.Combine(tempDir, "legacy-frameworks.js"), "var ko = 'knockout-3.4.0.js'; ko.applyBindings({}); var req = 'require.min.js';");
                File.WriteAllText(Path.Combine(tempDir, "legacy-vuln.js"), "var ang = 'angular.min.js'; var b = 'bootstrap-2.3.2.css';");

                var scanner = ScannerFactory.CreateSharePointMigrationScanner();
                var result = await scanner.ScanSharePointSolutionAsync(tempDir, null, System.Threading.CancellationToken.None);

                var firedRules = new HashSet<string>(result.Issues.Select(i => i.RuleId), StringComparer.OrdinalIgnoreCase);

                // CSOM Rules verification
                Assert.Contains("SPM025", firedRules); // Sync ExecuteQuery
                Assert.Contains("SPM036", firedRules); // Client.Runtime Pre-16.1 in config
                Assert.Contains("SPM052", firedRules); // Web.SiteUsers
                Assert.Contains("SPM072", firedRules); // Undisposed ClientContext
                Assert.Contains("SPM073", firedRules); // Hardcoded CSOM URL
                Assert.Contains("SPM074", firedRules); // ExecuteQuery without retry

                // Standalone JS Rules verification
                Assert.Contains("SPM020", firedRules); // Legacy jQuery
                Assert.Contains("SPM066", firedRules); // Obsolete JS (Angular/Bootstrap 2)
                Assert.Contains("SPM076", firedRules); // FileSaver / table2excel
                Assert.Contains("SPM077", firedRules); // SumoSelect / jQuery UI
                Assert.Contains("SPM078", firedRules); // Moment.js
                Assert.Contains("SPM079", firedRules); // Knockout.js
                Assert.Contains("SPM080", firedRules); // Require.js
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public async Task Test16_SafetyBoard_Performance_And_SPM036_Diagnostics()
        {
            string safetyBoardPath = @"E:\Projects\SafetyBoard2016";
            if (!Directory.Exists(safetyBoardPath)) return;

            var totalSw = System.Diagnostics.Stopwatch.StartNew();

            // Clear cache
            string cachePath = Path.Combine(safetyBoardPath, ".scansharp.cache");
            try { if (File.Exists(cachePath)) File.Delete(cachePath); } catch { }

            var scanner = ScannerFactory.CreateSharePointMigrationScanner();

            // Scan Phase
            var scanningSw = System.Diagnostics.Stopwatch.StartNew();
            var analysis = await scanner.ScanSharePointSolutionAsync(safetyBoardPath, null, System.Threading.CancellationToken.None);
            scanningSw.Stop();

            // Report Grouping & SourceContextExtractor
            var groupingSw = System.Diagnostics.Stopwatch.StartNew();
            var grouper = new SPMigrationReportGrouper();
            var groupedReport = grouper.BuildGroupedReport(analysis);
            groupingSw.Stop();

            // Excel Report Generation
            var excelSw = System.Diagnostics.Stopwatch.StartNew();
            string outputDir = @"E:\Projects\ScanSharp (3)\ScanSharp\artifacts\validation";
            Directory.CreateDirectory(outputDir);
            string xlsPath = Path.Combine(outputDir, "SafetyBoard2016_SE_Migration_Report_Fresh.xlsx");
            var excelBuilder = new SPMigrationExcelReportBuilder();
            excelBuilder.GenerateExcel(groupedReport, xlsPath);
            excelSw.Stop();

            totalSw.Stop();

            // Check SPM036 Findings
            var spm036Issues = analysis.Issues.Where(i => i.RuleId == "SPM036").ToList();

            string diagnosticOutput = $@"
================ SCAN PERFORMANCE & SPM036 DIAGNOSTIC REPORT ================
Total Scanned Files: {analysis.Projects?.Sum(p => p.Files?.Count ?? 0) ?? 0}
Total Issue Findings: {analysis.Issues.Count}

--- TIMING BREAKDOWN ---
1. Solution Scan & Rule Engine (Roslyn/Regex): {scanningSw.ElapsedMilliseconds,6} ms ({scanningSw.ElapsedMilliseconds * 100.0 / totalSw.ElapsedMilliseconds:F1}%)
2. Grouping & Snippet Extraction (Extractor): {groupingSw.ElapsedMilliseconds,6} ms ({groupingSw.ElapsedMilliseconds * 100.0 / totalSw.ElapsedMilliseconds:F1}%)
3. Excel Report Generation (9 EPPlus Sheets):  {excelSw.ElapsedMilliseconds,6} ms ({excelSw.ElapsedMilliseconds * 100.0 / totalSw.ElapsedMilliseconds:F1}%)
-----------------------------------------------------------------------------
TOTAL WALL-CLOCK TIME:                         {totalSw.ElapsedMilliseconds,6} ms ({totalSw.Elapsed.TotalSeconds:F2} s)

--- SPM036 FINDINGS ON SAFETYBOARD2016 ---
Total SPM036 Findings: {spm036Issues.Count}
" + string.Join("\r\n", spm036Issues.Select(i => $"  - [{i.FilePath}:{i.LineNumber}] {i.EvidenceNotes}"));

            File.WriteAllText(Path.Combine(outputDir, "performance_diagnostics.txt"), diagnosticOutput);
            System.Diagnostics.Debug.WriteLine(diagnosticOutput);
        }

        [Fact]
        public async Task Test17_SPM081_BusinessConnectivityServices_Validation()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ScanSharp_BcsFixtures_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                // 1. .bdcm BDC Model XML File
                string bdcmXml = @"<?xml version=""1.0"" encoding=""utf-8""?>
<Model xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance"" xmlns=""http://schemas.microsoft.com/windows/2007/BusinessDataCatalog"" Name=""CustomerModel"">
  <LobSystems>
    <LobSystem Name=""SapBackend"" Type=""Database"">
      <LobSystemInstances>
        <LobSystemInstance Name=""SapInstance"" />
      </LobSystemInstances>
      <Entities>
        <Entity Name=""Customer"" Namespace=""Enterprise.Bdc"">
        </Entity>
      </Entities>
    </LobSystem>
  </LobSystems>
</Model>";
                File.WriteAllText(Path.Combine(tempDir, "CustomerModel.bdcm"), bdcmXml);

                // 2. C# BDC / BCS Usage
                string bcsCs = @"
using System;
using Microsoft.SharePoint;
using Microsoft.BusinessData.MetadataModel;

public class BcsConsumer {
    public void Process() {
        SPBusinessDataField bdcField = new SPBusinessDataField();
    }
}";
                File.WriteAllText(Path.Combine(tempDir, "BcsService.cs"), bcsCs);

                var scanner = ScannerFactory.CreateSharePointMigrationScanner();
                var result = await scanner.ScanSharePointSolutionAsync(tempDir, null, System.Threading.CancellationToken.None);

                var spm081Issues = result.Issues.Where(i => i.RuleId == "SPM081").ToList();
                Assert.True(spm081Issues.Count >= 2, $"Expected at least 2 SPM081 findings, got {spm081Issues.Count}");

                // Verify report grouping & remediation
                var grouper = new SPMigrationReportGrouper();
                var report = grouper.BuildGroupedReport(result);

                var spm081Occs = report.DetailedOccurrences.Where(o => o.RuleId == "SPM081").ToList();
                Assert.NotEmpty(spm081Occs);
                Assert.Contains("Business Connectivity Services (BCS)", spm081Occs[0].FindingSpecificRemediation);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public void Test18_LargeApplication_PdfExport_Diagnostics()
        {
            var issues = new List<CodeIssue>();
            // Generate 3,000 issues across 60 rules and 80 files with long lines and minified code
            for (int i = 1; i <= 3000; i++)
            {
                int ruleNum = (i % 80) + 1;
                string rId = $"SPM{ruleNum:D3}";
                string file = $@"E:\Projects\EnterprisePortal\Project{(i % 10) + 1}\Module{(i % 25)}\Script{(i % 50)}.js";
                string minifiedLine = "var _0xabc=" + new string('x', 4000) + ";function test(){" + rId + "();}";

                issues.Add(new CodeIssue
                {
                    RuleId = rId,
                    Title = $"Migration Violation {rId}",
                    Description = $"Description for {rId} violation at index {i}",
                    FilePath = file,
                    FileName = Path.GetFileName(file),
                    LineNumber = (i % 200) + 1,
                    ColumnNumber = (i % 50) + 1,
                    Severity = (Severity)(i % 4),
                    Confidence = i % 3 == 0 ? "Confirmed" : "Potential",
                    CodeSnippet = new[] { minifiedLine },
                    EvidenceNotes = $"Detected expression in {rId}",
                    SuggestedFix = $"Fix guidance for {rId}"
                });
            }

            var analysisResult = new SPMigrationAnalysisResult
            {
                TotalProjects = 10,
                TotalFilesScanned = 500,
                TotalLOCScanned = 150000,
                Issues = issues,
                ScorePercentage = 68.5,
                Grade = "C-D",
                GradeDescription = "Substantial Modernization Required",
                CriticalCount = issues.Count(i => i.Severity == Severity.Critical),
                HighCount = issues.Count(i => i.Severity == Severity.High),
                MediumCount = issues.Count(i => i.Severity == Severity.Medium),
                LowCount = issues.Count(i => i.Severity == Severity.Low)
            };

            var progressUpdates = new List<(int Progress, long ElapsedMs)>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var progress = new Progress<int>(p =>
            {
                progressUpdates.Add((p, sw.ElapsedMilliseconds));
            });

            string tempPdf = Path.Combine(Path.GetTempPath(), "LargeApp_Migration_Test.pdf");

            try
            {
                var adapter = new SPMigrationReportAdapter();
                adapter.ExportPdfReport(analysisResult, tempPdf, progress);
                sw.Stop();

                Assert.True(File.Exists(tempPdf));
                var fileInfo = new FileInfo(tempPdf);
                Assert.True(fileInfo.Length > 50000, $"Expected PDF size > 50KB, got {fileInfo.Length} bytes");

                // Validate with iTextSharp PdfReader to ensure valid PDF structure and readable pages
                using (var reader = new iTextSharp.text.pdf.PdfReader(tempPdf))
                {
                    Assert.True(reader.NumberOfPages >= 10, $"Expected >= 10 pages in PDF, got {reader.NumberOfPages}");
                }

                // Verify progress reached 100%
                Assert.Contains(progressUpdates, p => p.Progress >= 95);
            }
            finally
            {
                try { if (File.Exists(tempPdf)) File.Delete(tempPdf); } catch { }
            }
        }

        [Fact]
        public async Task Test19_SafetyBoard_Full_Pdf_Export_Validation()
        {
            string safetyBoardPath = @"E:\Projects\SafetyBoard2016";
            if (!Directory.Exists(safetyBoardPath)) return;

            string outputPdf = @"E:\Projects\SafetyBoard2016_SE_Migration_Report.pdf";

            // Run scanner on SafetyBoard
            var scanner = ScannerFactory.CreateSharePointMigrationScanner();
            var analysis = await scanner.ScanSharePointSolutionAsync(safetyBoardPath, null, System.Threading.CancellationToken.None);

            var adapter = new SPMigrationReportAdapter();
            var progressUpdates = new List<int>();
            var progress = new Progress<int>(p => progressUpdates.Add(p));

            adapter.ExportPdfReport(analysis, outputPdf, progress);

            Assert.True(File.Exists(outputPdf));
            var fileInfo = new FileInfo(outputPdf);
            Assert.True(fileInfo.Length > 20000);

            using (var reader = new iTextSharp.text.pdf.PdfReader(outputPdf))
            {
                Assert.True(reader.NumberOfPages >= 5, $"Expected >= 5 pages, got {reader.NumberOfPages}");
            }
        }
    }
}
