using OfficeOpenXml;
using OfficeOpenXml.Style;
using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Generates structured, developer-friendly SharePoint SE migration Excel workbooks.
    /// Provides 9 dedicated sheets including prioritized queues, grouped findings, and full detailed occurrences.
    /// </summary>
    public class SPMigrationExcelReportBuilder
    {
        private static readonly Color HeaderDarkNavy = ColorTranslator.FromHtml("#0F172A");
        private static readonly Color HeaderAccentBlue = ColorTranslator.FromHtml("#0284C7");
        private static readonly Color LightRowBg = ColorTranslator.FromHtml("#F8FAFC");
        private static readonly Color BorderColor = ColorTranslator.FromHtml("#CBD5E1");

        public void GenerateExcel(SPMigrationGroupedReportModel model, string outputPath, IProgress<int> progress = null)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (string.IsNullOrWhiteSpace(outputPath)) throw new ArgumentException("Output path required", nameof(outputPath));

            var fi = new FileInfo(outputPath);
            if (fi.Exists) fi.Delete();

            using (var package = new ExcelPackage())
            {
                progress?.Report(5);

                // 1. Executive Summary
                var summarySheet = package.Workbook.Worksheets.Add("Executive Summary");
                BuildExecutiveSummarySheet(summarySheet, model);
                progress?.Report(15);

                // 2. Priority Queue
                var prioritySheet = package.Workbook.Worksheets.Add("Priority Queue");
                BuildPriorityQueueSheet(prioritySheet, model);
                progress?.Report(25);

                // 3. Issue Groups
                var groupsSheet = package.Workbook.Worksheets.Add("Issue Groups");
                BuildIssueGroupsSheet(groupsSheet, model);
                progress?.Report(40);

                // 4. Project Summary
                var projectSheet = package.Workbook.Worksheets.Add("Project Summary");
                BuildProjectSummarySheet(projectSheet, model);
                progress?.Report(55);

                // 5. File Summary
                var fileSheet = package.Workbook.Worksheets.Add("File Summary");
                BuildFileSummarySheet(fileSheet, model);
                progress?.Report(65);

                // 6. Detailed Findings (Full Occurrence Inventory)
                var detailedSheet = package.Workbook.Worksheets.Add("Detailed Findings");
                BuildDetailedFindingsSheet(detailedSheet, model);
                progress?.Report(80);

                // 7. Rule Coverage
                var coverageSheet = package.Workbook.Worksheets.Add("Rule Coverage");
                BuildRuleCoverageSheet(coverageSheet, model);
                progress?.Report(90);

                // 8. Effort Breakdown
                var effortSheet = package.Workbook.Worksheets.Add("Effort Breakdown");
                BuildEffortBreakdownSheet(effortSheet, model);
                progress?.Report(95);

                // 9. Microsoft References
                var refSheet = package.Workbook.Worksheets.Add("Microsoft References");
                BuildMicrosoftReferencesSheet(refSheet, model);
                progress?.Report(98);

                package.SaveAs(fi);
                progress?.Report(100);
            }
        }

        #region Sheet 1: Executive Summary

        private void BuildExecutiveSummarySheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            var a = model.SourceAnalysis;

            sheet.Cells[1, 1].Value = "SCANSHARP — SHAREPOINT 2016 → SHAREPOINT SE MIGRATION AUDIT";
            sheet.Cells[1, 1, 1, 4].Merge = true;
            sheet.Cells[1, 1].Style.Font.Size = 14;
            sheet.Cells[1, 1].Style.Font.Bold = true;
            sheet.Cells[1, 1].Style.Font.Color.SetColor(Color.White);
            sheet.Cells[1, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
            sheet.Cells[1, 1].Style.Fill.BackgroundColor.SetColor(HeaderDarkNavy);

            int row = 3;
            AddSummaryMetric(sheet, ref row, "Audit Metric", "Value", isHeader: true);
            AddSummaryMetric(sheet, ref row, "Scan Date", DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            AddSummaryMetric(sheet, ref row, "Confidence-Adjusted Migration Score", $"{a.ScorePercentage}%");
            AddSummaryMetric(sheet, ref row, "Migration Readiness Grade", a.Grade);
            AddSummaryMetric(sheet, ref row, "Readiness Indicator Description", a.GradeDescription);
            AddSummaryMetric(sheet, ref row, "Migration Blockers", a.MigrationBlockerCount.ToString());
            AddSummaryMetric(sheet, ref row, "Confirmed Security Findings", a.ConfirmedSecurityCount.ToString());
            AddSummaryMetric(sheet, ref row, "High-Risk Findings", a.HighRiskCount.ToString());
            AddSummaryMetric(sheet, ref row, "Potential Findings", a.PotentialCount.ToString());
            AddSummaryMetric(sheet, ref row, "Review Required Findings", a.ReviewCount.ToString());
            AddSummaryMetric(sheet, ref row, "Modernization Findings", a.ModernizationCount.ToString());
            AddSummaryMetric(sheet, ref row, "Total Raw Findings", a.TotalViolations.ToString());
            AddSummaryMetric(sheet, ref row, "Total Remediation Groups", model.TotalGroupsCount.ToString());
            AddSummaryMetric(sheet, ref row, "Total Files Scanned", a.TotalFilesScanned.ToString());
            AddSummaryMetric(sheet, ref row, "Total Lines of Code (LOC)", $"{a.TotalLOCScanned:N0}");
            AddSummaryMetric(sheet, ref row, "Discovered Projects", a.TotalProjects.ToString());
            AddSummaryMetric(sheet, ref row, "Total Estimated Remediation Effort", $"{a.TotalEstimatedEffortHours:F1} hours");
            AddSummaryMetric(sheet, ref row, "Count Integrity Verification", model.ReconciliationNotes);

            sheet.Column(1).Width = 38;
            sheet.Column(2).Width = 75;
        }

        private static void AddSummaryMetric(ExcelWorksheet sheet, ref int row, string label, string value, bool isHeader = false)
        {
            sheet.Cells[row, 1].Value = label;
            sheet.Cells[row, 2].Value = value;

            if (isHeader)
            {
                sheet.Cells[row, 1, row, 2].Style.Font.Bold = true;
                sheet.Cells[row, 1, row, 2].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[row, 1, row, 2].Style.Fill.BackgroundColor.SetColor(HeaderAccentBlue);
                sheet.Cells[row, 1, row, 2].Style.Font.Color.SetColor(Color.White);
            }
            else
            {
                sheet.Cells[row, 1].Style.Font.Bold = true;
                sheet.Cells[row, 1, row, 2].Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                sheet.Cells[row, 1, row, 2].Style.Border.Bottom.Color.SetColor(BorderColor);
            }
            row++;
        }

        #endregion

        #region Sheet 2: Priority Queue

        private void BuildPriorityQueueSheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            string[] headers = { "Priority", "Group ID", "Rule ID", "Rule Title", "Finding Subtype", "Severity", "Confidence", "Occurrences", "Files", "Projects", "Migration Impact" };
            SetSheetHeaders(sheet, headers);

            int row = 2;
            foreach (var g in model.Groups)
            {
                sheet.Cells[row, 1].Value = g.PriorityLabel;
                sheet.Cells[row, 2].Value = g.GroupId;
                sheet.Cells[row, 3].Value = g.RuleId;
                sheet.Cells[row, 4].Value = g.RuleTitle;
                sheet.Cells[row, 5].Value = g.FindingSubtype;
                sheet.Cells[row, 6].Value = g.Severity.ToString();
                sheet.Cells[row, 7].Value = g.PrimaryConfidence;
                sheet.Cells[row, 8].Value = g.TotalRawFindingsCount;
                sheet.Cells[row, 9].Value = g.AffectedFileCount;
                sheet.Cells[row, 10].Value = g.AffectedProjectCount;
                sheet.Cells[row, 11].Value = g.MigrationImpact;

                ApplyRowBorder(sheet, row, headers.Length);
                row++;
            }

            AutoFit(sheet, headers.Length);
        }

        #endregion

        #region Sheet 3: Issue Groups

        private void BuildIssueGroupsSheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            string[] headers = { "Group ID", "Rule ID", "Title", "Subtype", "Category", "Severity", "Confidence", "Occurrences", "Files", "Root Cause", "Why It Matters", "Migration Impact", "Recommended Fix", "Reference" };
            SetSheetHeaders(sheet, headers);

            int row = 2;
            foreach (var g in model.Groups)
            {
                sheet.Cells[row, 1].Value = g.GroupId;
                sheet.Cells[row, 2].Value = g.RuleId;
                sheet.Cells[row, 3].Value = g.RuleTitle;
                sheet.Cells[row, 4].Value = g.FindingSubtype;
                sheet.Cells[row, 5].Value = g.Category;
                sheet.Cells[row, 6].Value = g.Severity.ToString();
                sheet.Cells[row, 7].Value = g.PrimaryConfidence;
                sheet.Cells[row, 8].Value = g.TotalRawFindingsCount;
                sheet.Cells[row, 9].Value = g.AffectedFileCount;
                sheet.Cells[row, 10].Value = g.RootCause;
                sheet.Cells[row, 11].Value = g.WhyItMatters;
                sheet.Cells[row, 12].Value = g.MigrationImpact;
                sheet.Cells[row, 13].Value = g.RecommendedFix;
                sheet.Cells[row, 14].Value = g.OfficialReference;

                ApplyRowBorder(sheet, row, headers.Length);
                row++;
            }

            AutoFit(sheet, headers.Length);
        }

        #endregion

        #region Sheet 4: Project Summary

        private void BuildProjectSummarySheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            string[] headers = { "Project Name", "Total Findings", "Confirmed", "High", "Potential", "Review", "Modernization", "Affected Files", "Top Affected Rules", "Estimated Effort (Hours)" };
            SetSheetHeaders(sheet, headers);

            int row = 2;
            foreach (var p in model.ProjectSummaries)
            {
                sheet.Cells[row, 1].Value = p.ProjectName;
                sheet.Cells[row, 2].Value = p.TotalFindings;
                sheet.Cells[row, 3].Value = p.ConfirmedFindings;
                sheet.Cells[row, 4].Value = p.HighConfidenceFindings;
                sheet.Cells[row, 5].Value = p.PotentialFindings;
                sheet.Cells[row, 6].Value = p.ReviewFindings;
                sheet.Cells[row, 7].Value = p.ModernizationFindings;
                sheet.Cells[row, 8].Value = p.AffectedFilesCount;
                sheet.Cells[row, 9].Value = string.Join(", ", p.TopAffectedRules);
                sheet.Cells[row, 10].Value = p.EstimatedEffortHours;

                ApplyRowBorder(sheet, row, headers.Length);
                row++;
            }

            AutoFit(sheet, headers.Length);
        }

        #endregion

        #region Sheet 5: File Summary

        private void BuildFileSummarySheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            string[] headers = { "File Path", "File Name", "Project", "Total Findings", "Highest Priority", "Rules Present" };
            SetSheetHeaders(sheet, headers);

            int row = 2;
            foreach (var f in model.FileSummaries)
            {
                sheet.Cells[row, 1].Value = f.FilePath;
                sheet.Cells[row, 2].Value = f.FileName;
                sheet.Cells[row, 3].Value = f.ProjectName;
                sheet.Cells[row, 4].Value = f.TotalFindings;
                sheet.Cells[row, 5].Value = f.HighestPriority.ToString().Substring(0, 2);
                sheet.Cells[row, 6].Value = string.Join(", ", f.RulesPresent);

                ApplyRowBorder(sheet, row, headers.Length);
                row++;
            }

            AutoFit(sheet, headers.Length);
        }

        #endregion

        #region Sheet 6: Detailed Findings (All Occurrences)

        private void BuildDetailedFindingsSheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            string[] headers = {
                "Index", "RuleId", "GroupId", "Subtype", "Project", "File",
                "Class", "Method", "ScopeContext", "Line", "Column", "Severity", "Confidence",
                "DetectedExpression", "SpecificRemediation", "TaintState", "CamlFilters", "DisposalOwnership",
                "SourceSnippet", "MigrationImpact", "SecurityImpact", "Evidence", "Recommendation", "RelatedFindings", "DuplicateCount"
            };
            SetSheetHeaders(sheet, headers);

            int row = 2;
            foreach (var occ in model.DetailedOccurrences)
            {
                sheet.Cells[row, 1].Value = occ.OccurrenceIndex;
                sheet.Cells[row, 2].Value = occ.RuleId;
                sheet.Cells[row, 3].Value = occ.GroupId;
                sheet.Cells[row, 4].Value = occ.FindingSubtype;
                sheet.Cells[row, 5].Value = occ.ProjectName;
                sheet.Cells[row, 6].Value = occ.FileName;
                sheet.Cells[row, 7].Value = occ.ClassName;
                sheet.Cells[row, 8].Value = occ.MethodName;
                sheet.Cells[row, 9].Value = occ.SourceContextScope;
                sheet.Cells[row, 10].Value = occ.LineNumber;
                sheet.Cells[row, 11].Value = occ.ColumnNumber;
                sheet.Cells[row, 12].Value = occ.Severity.ToString();
                sheet.Cells[row, 13].Value = occ.Confidence;
                sheet.Cells[row, 14].Value = occ.DetectedExpression;
                sheet.Cells[row, 15].Value = occ.FindingSpecificRemediation;
                sheet.Cells[row, 16].Value = occ.TaintState;
                sheet.Cells[row, 17].Value = occ.CamlFilterFields;
                sheet.Cells[row, 18].Value = occ.DisposalOwnership;

                // Full 11-line extracted source window or fallback snippet
                string snippetContent;
                if (occ.SourceWindow != null && occ.SourceWindow.Length > 0 && string.IsNullOrEmpty(occ.SourceUnavailableReason))
                {
                    snippetContent = string.Join("\r\n", occ.SourceWindow);
                }
                else if (!string.IsNullOrWhiteSpace(occ.SourceSnippet))
                {
                    snippetContent = occ.SourceSnippet;
                }
                else
                {
                    snippetContent = occ.SourceUnavailableReason ?? string.Empty;
                }
                sheet.Cells[row, 19].Value = snippetContent;

                sheet.Cells[row, 20].Value = occ.MigrationImpact;
                sheet.Cells[row, 21].Value = occ.SecurityImpact;
                sheet.Cells[row, 22].Value = occ.EvidenceNotes;
                sheet.Cells[row, 23].Value = occ.SuggestedFix;
                sheet.Cells[row, 24].Value = string.Join(", ", occ.RelatedFindings);
                sheet.Cells[row, 25].Value = occ.DuplicateCount;

                ApplyRowBorder(sheet, row, headers.Length);
                row++;
            }

            AutoFit(sheet, headers.Length);
        }

        #endregion

        #region Sheet 7: Rule Coverage

        private void BuildRuleCoverageSheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            string[] headers = { "Rule ID", "Title", "Category", "Severity", "Findings Count", "Evaluation Status" };
            SetSheetHeaders(sheet, headers);

            var activeRuleMap = model.DetailedOccurrences
                .GroupBy(o => o.RuleId)
                .ToDictionary(g => g.Key, g => g.Sum(o => o.DuplicateCount), StringComparer.OrdinalIgnoreCase);

            int row = 2;
            for (int i = 1; i <= 80; i++)
            {
                string rId = $"SPM{i:D3}";
                int count = activeRuleMap.TryGetValue(rId, out var c) ? c : 0;
                var group = model.Groups.FirstOrDefault(g => g.RuleId == rId);

                sheet.Cells[row, 1].Value = rId;
                sheet.Cells[row, 2].Value = group?.RuleTitle ?? $"{rId} Check";
                sheet.Cells[row, 3].Value = group?.Category ?? "SharePoint";
                sheet.Cells[row, 4].Value = group?.Severity.ToString() ?? "Medium";
                sheet.Cells[row, 5].Value = count;
                sheet.Cells[row, 6].Value = count > 0 ? "Findings Detected" : "Clean (No Violations)";

                ApplyRowBorder(sheet, row, headers.Length);
                row++;
            }

            AutoFit(sheet, headers.Length);
        }

        #endregion

        #region Sheet 8 & 9: Effort & References

        private void BuildEffortBreakdownSheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            string[] headers = { "Rule ID", "Remediation Topic", "Base Hours", "Per-Violation Hours", "Finding Count", "Total Hours" };
            SetSheetHeaders(sheet, headers);

            var activeRules = model.DetailedOccurrences.GroupBy(o => o.RuleId).OrderBy(g => g.Key).ToList();
            int row = 2;

            foreach (var rg in activeRules)
            {
                string ruleId = rg.Key;
                int count = rg.Sum(o => o.DuplicateCount);
                double baseH = 2.0;
                double perViol = 0.5;
                if (SPMigrationScoreEngine.RuleEffortProfiles.TryGetValue(ruleId, out var prof))
                {
                    baseH = prof.BaseHours;
                    perViol = prof.PerViolationHours;
                }
                double total = baseH + (count * perViol);

                var sample = model.Groups.FirstOrDefault(g => g.RuleId == ruleId);
                sheet.Cells[row, 1].Value = ruleId;
                sheet.Cells[row, 2].Value = sample?.RuleTitle ?? ruleId;
                sheet.Cells[row, 3].Value = baseH;
                sheet.Cells[row, 4].Value = perViol;
                sheet.Cells[row, 5].Value = count;
                sheet.Cells[row, 6].Value = total;

                ApplyRowBorder(sheet, row, headers.Length);
                row++;
            }

            AutoFit(sheet, headers.Length);
        }

        private void BuildMicrosoftReferencesSheet(ExcelWorksheet sheet, SPMigrationGroupedReportModel model)
        {
            string[] headers = { "Topic", "Official Microsoft Reference", "Documentation URL" };
            SetSheetHeaders(sheet, headers);

            var refs = new (string Topic, string Ref, string Url)[]
            {
                ("SharePoint SE Upgrade Process", "Overview of the upgrade process to SharePoint Server Subscription Edition", "https://learn.microsoft.com/en-us/sharepoint/upgrade-and-update/overview-of-the-upgrade-process-sharepoint-server-subscription-edition"),
                ("CAML Query Schema", "Query Schema in SharePoint", "https://learn.microsoft.com/en-us/sharepoint/dev/schema/query-schema"),
                ("Memory Disposal Best Practices", "Disposing Objects in SharePoint Server", "https://learn.microsoft.com/en-us/previous-versions/office/developer/sharepoint-2010/aa973248(v=office.14)"),
                ("Client-Side Object Model (CSOM)", "Complete basic operations using SharePoint client library APIs", "https://learn.microsoft.com/en-us/sharepoint/dev/sp-add-ins/complete-basic-operations-using-sharepoint-client-library-apis"),
                ("App-Only Authentication", "Elevated permissions and app-only tokens in SharePoint", "https://learn.microsoft.com/en-us/sharepoint/dev/solution-guidance/security-apponly-azureacs")
            };

            int row = 2;
            foreach (var r in refs)
            {
                sheet.Cells[row, 1].Value = r.Topic;
                sheet.Cells[row, 2].Value = r.Ref;
                sheet.Cells[row, 3].Value = r.Url;

                ApplyRowBorder(sheet, row, headers.Length);
                row++;
            }

            AutoFit(sheet, headers.Length);
        }

        #endregion

        #region Excel Styling Helpers

        private static void SetSheetHeaders(ExcelWorksheet sheet, string[] headers)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = sheet.Cells[1, i + 1];
                cell.Value = headers[i];
                cell.Style.Font.Bold = true;
                cell.Style.Font.Color.SetColor(Color.White);
                cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                cell.Style.Fill.BackgroundColor.SetColor(HeaderDarkNavy);
                cell.Style.Border.Bottom.Style = ExcelBorderStyle.Medium;
                cell.Style.Border.Bottom.Color.SetColor(HeaderAccentBlue);
            }
        }

        private static void ApplyRowBorder(ExcelWorksheet sheet, int row, int cols)
        {
            sheet.Cells[row, 1, row, cols].Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
            sheet.Cells[row, 1, row, cols].Style.Border.Bottom.Color.SetColor(BorderColor);
            if (row % 2 == 1)
            {
                sheet.Cells[row, 1, row, cols].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[row, 1, row, cols].Style.Fill.BackgroundColor.SetColor(LightRowBg);
            }
        }

        private static void AutoFit(ExcelWorksheet sheet, int cols)
        {
            for (int c = 1; c <= cols; c++)
            {
                sheet.Column(c).Width = 22;
            }
        }

        #endregion
    }
}
