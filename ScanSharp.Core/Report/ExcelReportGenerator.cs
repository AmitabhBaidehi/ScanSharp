using OfficeOpenXml;
using OfficeOpenXml.Style;
using ScanSharp.Core.Models;
using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ScanSharp.Core.Report
{
    public class ExcelReportGenerator
    {
        public void ExportToExcel(ScanResult result, string outputPath, IProgress<int> progress = null)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));

            progress?.Report(5);
            var filteredIssues = result.Issues.Where(i => !i.IsSuppressed).ToList();
            var filteredResult = new ScanResult
            {
                Solution = result.Solution,
                Issues = filteredIssues,
                Errors = result.Errors,
                Summary = result.Summary,
                Score = result.Score,
                ScanDuration = result.ScanDuration,
                ScanDate = result.ScanDate,
                DuplicateBlocks = result.DuplicateBlocks
            };
            result = filteredResult;

            using (var package = new ExcelPackage())
            {
                progress?.Report(15);
                // 1. Summary Sheet
                var summarySheet = package.Workbook.Worksheets.Add("Summary");
                CreateSummarySheet(summarySheet, result);
                progress?.Report(30);

                // 2. All Issues Sheet
                var issuesSheet = package.Workbook.Worksheets.Add("All Issues");
                CreateIssuesSheet(issuesSheet, result);
                progress?.Report(55);

                // 3. Dynamic Top Category Sheets
                var topCategories = result.Issues
                    .GroupBy(i => !string.IsNullOrWhiteSpace(i.IssueType) ? i.IssueType : "Other")
                    .OrderByDescending(g => g.Count())
                    .Take(4)
                    .Select(g => g.Key)
                    .ToList();

                if (topCategories.Count == 0)
                {
                    topCategories = new System.Collections.Generic.List<string> { IssueTypeConstants.Security, IssueTypeConstants.Performance };
                }

                foreach (var cat in topCategories)
                {
                    string sheetName = $"{cat} Issues";
                    if (sheetName.Length > 31) sheetName = sheetName.Substring(0, 31);
                    var catSheet = package.Workbook.Worksheets.Add(sheetName);
                    catSheet.TabColor = cat.Equals("Security", StringComparison.OrdinalIgnoreCase) || cat.Equals("Full-Trust", StringComparison.OrdinalIgnoreCase) ? Color.Red : Color.Orange;
                    CreateCategorySheet(catSheet, result, cat);
                }
                progress?.Report(75);

                // 5. By Project
                var projectSheet = package.Workbook.Worksheets.Add("By Project");
                CreateByProjectSheet(projectSheet, result);
                progress?.Report(85);

                // 6. Rule Summary
                var ruleSheet = package.Workbook.Worksheets.Add("Rule Summary");
                CreateRuleSummarySheet(ruleSheet, result);

                // 7. Duplicate Code
                var duplicateSheet = package.Workbook.Worksheets.Add("Duplicate Code");
                CreateDuplicateSheet(duplicateSheet, result);
                progress?.Report(95);

                // Finalize and save
                FileInfo fi = new FileInfo(outputPath);
                if (fi.Exists) fi.Delete();
                package.SaveAs(fi);
                progress?.Report(100);
            }
        }

        private void CreateDuplicateSheet(ExcelWorksheet sheet, ScanResult result)
        {
            string[] headers = { "Group", "Similarity", "Occurrences", "Structural Hash", "Method", "File Path", "Line", "Shared Code Snippet" };

            for (int i = 0; i < headers.Length; i++)
            {
                sheet.Cells[1, i + 1].Value = headers[i];
                sheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(ColorTranslator.FromHtml("#1A1A2E"));
                sheet.Cells[1, i + 1].Style.Font.Color.SetColor(Color.White);
                sheet.Cells[1, i + 1].Style.Font.Bold = true;
            }

            if (result.DuplicateBlocks == null || result.DuplicateBlocks.Count == 0)
            {
                sheet.Cells[2, 1].Value = "No duplicate code blocks found across the solution.";
                sheet.Cells[2, 1, 2, headers.Length].Merge = true;
                return;
            }

            int row = 2;
            int groupIndex = 1;
            foreach (var group in result.DuplicateBlocks)
            {
                foreach (var loc in group.Locations)
                {
                    sheet.Cells[row, 1].Value = "Group " + groupIndex;
                    sheet.Cells[row, 2].Value = group.Similarity;
                    sheet.Cells[row, 3].Value = group.Locations.Count;
                    sheet.Cells[row, 4].Value = group.Hash;
                    sheet.Cells[row, 5].Value = loc.MethodName;
                    sheet.Cells[row, 6].Value = loc.FilePath;
                    sheet.Cells[row, 7].Value = loc.LineNumber;
                    sheet.Cells[row, 8].Value = group.Snippet;

                    row++;
                }
                groupIndex++;
            }

            sheet.Column(1).AutoFit();
            sheet.Column(2).AutoFit();
            sheet.Column(3).AutoFit();
            sheet.Column(4).AutoFit();
            sheet.Column(5).AutoFit();
            sheet.Column(6).AutoFit();
            sheet.Column(7).AutoFit();
        }

        private void CreateSummarySheet(ExcelWorksheet sheet, ScanResult result)
        {
            // Title
            sheet.Cells["A1:D1"].Merge = true;
            sheet.Cells["A1"].Value = "ScanSharp Report — " + result.SolutionName;
            sheet.Cells["A1"].Style.Font.Size = 20;
            sheet.Cells["A1"].Style.Font.Bold = true;
            
            sheet.Cells["A3"].Value = "Scan Date:";
            sheet.Cells["B3"].Value = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            
            sheet.Cells["A4"].Value = "Overall Score:";
            sheet.Cells["B4"].Value = result.Summary.OverallScore + "%";
            
            sheet.Cells["A5"].Value = "Grade:";
            sheet.Cells["B5"].Value = result.Summary.OverallGrade;

            // Issue Matrix Table
            sheet.Cells["A7"].Value = "Issue Breakdown (Category x Severity)";
            sheet.Cells["A7"].Style.Font.Bold = true;
            
            string[] severities = { "Critical", "High", "Medium", "Low" };
            var categories = result.Issues
                .Select(i => !string.IsNullOrWhiteSpace(i.IssueType) ? i.IssueType : "Other")
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();

            if (categories.Count == 0)
            {
                categories = new System.Collections.Generic.List<string> { 
                    IssueTypeConstants.Documentation, IssueTypeConstants.DeadCode, IssueTypeConstants.Naming,
                    IssueTypeConstants.Complexity, IssueTypeConstants.Security, IssueTypeConstants.Performance,
                    IssueTypeConstants.AspNet, IssueTypeConstants.SharePoint, IssueTypeConstants.JavaScript,
                    IssueTypeConstants.Css, IssueTypeConstants.Config, IssueTypeConstants.CodeQuality 
                };
            }

            // Headers
            for (int i = 0; i < severities.Length; i++)
                sheet.Cells[8, i + 2].Value = severities[i];

            // Rows
            for (int r = 0; r < categories.Count; r++)
            {
                string catName = categories[r];
                sheet.Cells[r + 9, 1].Value = catName;
                for (int c = 0; c < severities.Length; c++)
                {
                    int count = result.Issues.Count(i => 
                        (i.IssueType ?? string.Empty).Equals(catName, StringComparison.OrdinalIgnoreCase) && 
                        i.Severity.ToString().Equals(severities[c], StringComparison.OrdinalIgnoreCase));
                    sheet.Cells[r + 9, c + 2].Value = count;
                }
            }
            
            sheet.Column(1).AutoFit();
        }

        private void CreateIssuesSheet(ExcelWorksheet sheet, ScanResult result)
        {
            bool includeSuggestedFix = result.Issues.Any(i => i.HasSpecificSuggestedFix);
            System.Collections.Generic.List<string> headersList = new System.Collections.Generic.List<string> 
            { 
                "RuleId", "Severity", "Category", "Project", "File", "Line", "Method", "Description", "Recommendation" 
            };
            if (includeSuggestedFix)
            {
                headersList.Add("SuggestedFix");
            }
            string[] headers = headersList.ToArray();

            for (int i = 0; i < headers.Length; i++)
            {
                sheet.Cells[1, i + 1].Value = headers[i];
                sheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(ColorTranslator.FromHtml("#1A1A2E"));
                sheet.Cells[1, i + 1].Style.Font.Color.SetColor(Color.White);
                sheet.Cells[1, i + 1].Style.Font.Bold = true;
            }

            int row = 2;
            int maxCol = includeSuggestedFix ? 10 : 9;
            foreach (var i in result.Issues)
            {
                sheet.Cells[row, 1].Value = i.RuleId;
                sheet.Cells[row, 2].Value = i.Severity.ToString();
                sheet.Cells[row, 3].Value = i.IssueType;
                sheet.Cells[row, 4].Value = i.ProjectName;
                sheet.Cells[row, 5].Value = i.FileName;
                sheet.Cells[row, 6].Value = i.LineNumber;
                sheet.Cells[row, 7].Value = i.MethodName;
                sheet.Cells[row, 8].Value = i.Description;
                sheet.Cells[row, 9].Value = i.Recommendation;
                if (includeSuggestedFix)
                {
                    sheet.Cells[row, 10].Value = i.HasSpecificSuggestedFix ? i.SuggestedFix : string.Empty;
                }

                // Alternate row color
                if (row % 2 != 0)
                {
                    sheet.Cells[row, 1, row, maxCol].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    sheet.Cells[row, 1, row, maxCol].Style.Fill.BackgroundColor.SetColor(ColorTranslator.FromHtml("#F5F5F5"));
                }
                row++;
            }

            // Formatting
            sheet.View.FreezePanes(2, 1);
            sheet.Cells[1, 1, row - 1, maxCol].AutoFilter = true;
            for (int c = 1; c <= maxCol; c++) sheet.Column(c).AutoFit();

            // Conditional formatting for Severity
            AddSeverityFormatting(sheet, 2, "Critical", Color.Red);
            AddSeverityFormatting(sheet, 2, "High", Color.Orange);
            AddSeverityFormatting(sheet, 2, "Medium", Color.Yellow);
            AddSeverityFormatting(sheet, 2, "Low", Color.LightBlue);
        }

        private void CreateCategorySheet(ExcelWorksheet sheet, ScanResult result, string category)
        {
            var categoryIssues = result.Issues.Where(x => (x.IssueType ?? string.Empty).Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();
            bool includeSuggestedFix = categoryIssues.Any(i => i.HasSpecificSuggestedFix);
            System.Collections.Generic.List<string> headersList = new System.Collections.Generic.List<string> 
            { 
                "RuleId", "Severity", "Category", "Project", "File", "Line", "Method", "Description" 
            };
            if (includeSuggestedFix)
            {
                headersList.Add("SuggestedFix");
            }
            string[] headers = headersList.ToArray();

            for (int i = 0; i < headers.Length; i++)
            {
                sheet.Cells[1, i + 1].Value = headers[i];
                sheet.Cells[1, i + 1].Style.Font.Bold = true;
            }

            int row = 2;
            foreach (var i in categoryIssues)
            {
                sheet.Cells[row, 1].Value = i.RuleId;
                sheet.Cells[row, 2].Value = i.Severity.ToString();
                sheet.Cells[row, 3].Value = i.IssueType;
                sheet.Cells[row, 4].Value = i.ProjectName;
                sheet.Cells[row, 5].Value = i.FileName;
                sheet.Cells[row, 6].Value = i.LineNumber;
                sheet.Cells[row, 7].Value = i.MethodName;
                sheet.Cells[row, 8].Value = i.Description;
                if (includeSuggestedFix)
                {
                    sheet.Cells[row, 9].Value = i.HasSpecificSuggestedFix ? i.SuggestedFix : string.Empty;
                }
                row++;
            }
            sheet.Cells.AutoFitColumns();
        }

        private void CreateByProjectSheet(ExcelWorksheet sheet, ScanResult result)
        {
            int row = 1;
            foreach (var proj in result.Projects)
            {
                sheet.Cells[row, 1, row, 5].Merge = true;
                sheet.Cells[row, 1].Value = "PROJECT: " + proj.Name;
                sheet.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(Color.DarkBlue);
                sheet.Cells[row, 1].Style.Font.Color.SetColor(Color.White);
                sheet.Cells[row, 1].Style.Font.Bold = true;
                row++;

                var projIssues = result.Issues.Where(i => i.ProjectName == proj.Name);
                foreach (var i in projIssues)
                {
                    sheet.Cells[row, 1].Value = i.Severity.ToString();
                    sheet.Cells[row, 2].Value = i.FileName;
                    sheet.Cells[row, 3].Value = i.LineNumber;
                    sheet.Cells[row, 4].Value = i.Description;
                    row++;
                }
                row += 2; // Spacer
            }
            sheet.Column(1).AutoFit();
            sheet.Column(4).Width = 100;
        }

        private void CreateRuleSummarySheet(ExcelWorksheet sheet, ScanResult result)
        {
            string[] headers = { "RuleId", "Description", "Severity", "Violation Count" };
            for (int i = 0; i < headers.Length; i++) { sheet.Cells[1, i + 1].Value = headers[i]; sheet.Cells[1, i + 1].Style.Font.Bold = true; }

            var ruleGroup = result.Issues.GroupBy(i => i.RuleId)
                .Select(g => new { 
                    Id = g.Key, 
                    Count = g.Count(), 
                    Desc = g.First().Description, 
                    Sev = g.First().Severity 
                })
                .OrderByDescending(r => r.Count);

            int row = 2;
            foreach (var r in ruleGroup)
            {
                sheet.Cells[row, 1].Value = r.Id;
                sheet.Cells[row, 2].Value = r.Desc;
                sheet.Cells[row, 3].Value = r.Sev.ToString();
                sheet.Cells[row, 4].Value = r.Count;
                row++;
            }
            sheet.Column(2).Width = 80;
            sheet.Cells.AutoFitColumns(0);
        }

        private void AddSeverityFormatting(ExcelWorksheet sheet, int startRow, string severity, Color color)
        {
            // Simple manual loop for EPPlus 4.x compatibility instead of complex conditional formatting expressions
            var range = sheet.Cells[startRow, 2, sheet.Dimension.End.Row, 2];
            foreach (var cell in range)
            {
                if (cell.Text == severity)
                {
                    cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    cell.Style.Fill.BackgroundColor.SetColor(color);
                }
            }
        }

        /// <summary>
        /// Exports database schema summary and static review violations to Excel worksheets.
        /// </summary>
        public void ExportDatabaseToExcel(ScanSharp.Core.Models.Database.DatabaseModel dbModel, System.Collections.Generic.List<CodeIssue> dbIssues, string outputPath)
        {
            if (dbModel == null) throw new ArgumentNullException(nameof(dbModel));

            var realViolations = dbIssues.Where(i => i.RuleId != "SR_ERR" && i.RuleId != "SR_ENC").ToList();
            var notAnalyzed = dbIssues.Where(i => i.RuleId == "SR_ERR" || i.RuleId == "SR_ENC").ToList();

            using (var package = new ExcelPackage())
            {
                // 1. Database Summary Sheet
                var summarySheet = package.Workbook.Worksheets.Add("Database Summary");
                CreateDatabaseSummarySheet(summarySheet, dbModel, realViolations, notAnalyzed);

                // 2. Database Schema Sheet
                var schemaSheet = package.Workbook.Worksheets.Add("Database Schema");
                CreateDatabaseSchemaSheet(schemaSheet, dbModel);

                // 2.1. Table Relationships Sheet
                var relationshipsSheet = package.Workbook.Worksheets.Add("Table Relationships");
                CreateDatabaseRelationshipsSheet(relationshipsSheet, dbModel);

                // 3. Database Violations Sheet
                var violationsSheet = package.Workbook.Worksheets.Add("Database Violations");
                CreateDatabaseViolationsSheet(violationsSheet, realViolations);

                // 4. Objects Not Analyzed Sheet
                if (notAnalyzed.Count > 0)
                {
                    var notAnalyzedSheet = package.Workbook.Worksheets.Add("Objects Not Analyzed");
                    CreateDatabaseNotAnalyzedSheet(notAnalyzedSheet, notAnalyzed);
                }

                FileInfo fi = new FileInfo(outputPath);
                if (fi.Exists) fi.Delete();
                package.SaveAs(fi);
            }
        }

        private void CreateDatabaseSummarySheet(ExcelWorksheet sheet, ScanSharp.Core.Models.Database.DatabaseModel dbModel, System.Collections.Generic.List<CodeIssue> realViolations, System.Collections.Generic.List<CodeIssue> notAnalyzed)
        {
            sheet.Cells[1, 1].Value = "Database Analysis Summary Report";
            sheet.Cells[1, 1].Style.Font.Size = 16;
            sheet.Cells[1, 1].Style.Font.Bold = true;

            sheet.Cells[3, 1].Value = "Server Version";
            sheet.Cells[3, 2].Value = dbModel.ServerVersion ?? "N/A";
            sheet.Cells[4, 1].Value = "Database Name";
            sheet.Cells[4, 2].Value = dbModel.DatabaseName ?? "N/A";
            sheet.Cells[5, 1].Value = "Total Tables";
            sheet.Cells[5, 2].Value = dbModel.Tables.Count;
            sheet.Cells[6, 1].Value = "Total FK Relationships";
            sheet.Cells[6, 2].Value = dbModel.ForeignKeys.Count;
            sheet.Cells[7, 1].Value = "Total Routines Scanned";
            sheet.Cells[7, 2].Value = dbModel.Objects.Count;
            sheet.Cells[8, 1].Value = "Total SQL Violations";
            sheet.Cells[8, 2].Value = realViolations.Count;
            sheet.Cells[9, 1].Value = "Routines Not Analyzed";
            sheet.Cells[9, 2].Value = notAnalyzed.Count;

            int permissionDeniedCount = notAnalyzed.Count(i => i.RuleId == "SR_ERR");
            int encryptedCount = notAnalyzed.Count(i => i.RuleId == "SR_ENC");

            sheet.Cells[10, 1].Value = "Not Analyzed (Permissions)";
            sheet.Cells[10, 2].Value = permissionDeniedCount;
            sheet.Cells[11, 1].Value = "Not Analyzed (Encrypted)";
            sheet.Cells[11, 2].Value = encryptedCount;

            for (int r = 3; r <= 11; r++)
            {
                sheet.Cells[r, 1].Style.Font.Bold = true;
            }

            int totalRoutinesCount = dbModel.Objects.Count;
            if (totalRoutinesCount > 0 && ((double)permissionDeniedCount / totalRoutinesCount) >= 0.8)
            {
                sheet.Cells[13, 1].Value = $"WARNING: {permissionDeniedCount} of {totalRoutinesCount} routines could not be analyzed due to insufficient VIEW DEFINITION permissions. Grant this permission to the connecting login and re-scan for a complete analysis.";
                sheet.Cells[13, 1, 13, 4].Merge = true;
                sheet.Cells[13, 1].Style.Font.Color.SetColor(Color.Red);
                sheet.Cells[13, 1].Style.Font.Bold = true;
                sheet.Cells[13, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[13, 1].Style.Fill.BackgroundColor.SetColor(Color.MistyRose);
            }

            sheet.Column(1).Width = 25;
            sheet.Column(2).Width = 35;
        }

        private void CreateDatabaseNotAnalyzedSheet(ExcelWorksheet sheet, System.Collections.Generic.List<CodeIssue> notAnalyzed)
        {
            string[] headers = { "Routine Name", "Status", "Detailed Reason" };
            for (int i = 0; i < headers.Length; i++)
            {
                sheet.Cells[1, i + 1].Value = headers[i];
                sheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(ColorTranslator.FromHtml("#1A1A2E"));
                sheet.Cells[1, i + 1].Style.Font.Color.SetColor(Color.White);
                sheet.Cells[1, i + 1].Style.Font.Bold = true;
            }

            int row = 2;
            foreach (var issue in notAnalyzed.OrderBy(i => i.FileName))
            {
                string status = issue.RuleId == "SR_ENC" ? "Encrypted" : "Permission Denied";
                sheet.Cells[row, 1].Value = issue.FileName;
                sheet.Cells[row, 2].Value = status;
                sheet.Cells[row, 3].Value = issue.Description;
                row++;
            }

            sheet.Column(1).Width = 40;
            sheet.Column(2).Width = 20;
            sheet.Column(3).Width = 60;
        }

        private void CreateDatabaseSchemaSheet(ExcelWorksheet sheet, ScanSharp.Core.Models.Database.DatabaseModel dbModel)
        {
            string[] headers = { "Table Name", "Columns Count", "PK Columns Count", "Indexed Columns Count" };
            for (int i = 0; i < headers.Length; i++)
            {
                sheet.Cells[1, i + 1].Value = headers[i];
                sheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(ColorTranslator.FromHtml("#1A1A2E"));
                sheet.Cells[1, i + 1].Style.Font.Color.SetColor(Color.White);
                sheet.Cells[1, i + 1].Style.Font.Bold = true;
            }

            int row = 2;
            foreach (var t in dbModel.Tables)
            {
                sheet.Cells[row, 1].Value = t.FullName;
                sheet.Cells[row, 2].Value = t.Columns.Count;
                sheet.Cells[row, 3].Value = t.Columns.Count(c => c.IsPrimaryKey);
                sheet.Cells[row, 4].Value = t.IndexedColumns.Count;
                row++;
            }

            sheet.Column(1).Width = 40;
            sheet.Cells.AutoFitColumns(0);
        }

        private void CreateDatabaseViolationsSheet(ExcelWorksheet sheet, System.Collections.Generic.List<CodeIssue> dbIssues)
        {
            string[] headers = { "Routine Name", "Rule ID", "Severity", "Category", "Line Number", "Description", "Recommendation", "Suggested Fix" };
            for (int i = 0; i < headers.Length; i++)
            {
                sheet.Cells[1, i + 1].Value = headers[i];
                sheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(ColorTranslator.FromHtml("#1A1A2E"));
                sheet.Cells[1, i + 1].Style.Font.Color.SetColor(Color.White);
                sheet.Cells[1, i + 1].Style.Font.Bold = true;
            }

            int row = 2;
            foreach (var issue in dbIssues)
            {
                sheet.Cells[row, 1].Value = issue.FileName;
                sheet.Cells[row, 2].Value = issue.RuleId;
                sheet.Cells[row, 3].Value = issue.Severity.ToString();
                sheet.Cells[row, 4].Value = issue.IssueType;
                sheet.Cells[row, 5].Value = issue.LineNumber;
                sheet.Cells[row, 6].Value = issue.Description;
                sheet.Cells[row, 7].Value = issue.Recommendation;
                sheet.Cells[row, 8].Value = issue.SuggestedFix;
                row++;
            }

            sheet.Column(1).Width = 40;
            sheet.Column(6).Width = 50;
            sheet.Column(7).Width = 50;
            sheet.Column(8).Width = 50;

            // Apply Severity Highlights
            AddSeverityFormatting(sheet, 2, "Critical", Color.Red);
            AddSeverityFormatting(sheet, 2, "High", Color.Orange);
            AddSeverityFormatting(sheet, 2, "Medium", Color.Yellow);
        }

        private void CreateDatabaseRelationshipsSheet(ExcelWorksheet sheet, ScanSharp.Core.Models.Database.DatabaseModel dbModel)
        {
            sheet.Cells[1, 1].Value = "Table Relationships Report";
            sheet.Cells[1, 1].Style.Font.Size = 14;
            sheet.Cells[1, 1].Style.Font.Bold = true;

            string[] headers = { "Table Name", "Relationship Type", "Connected Table", "Description", "Constraint Name" };
            for (int i = 0; i < headers.Length; i++)
            {
                sheet.Cells[3, i + 1].Value = headers[i];
                sheet.Cells[3, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                sheet.Cells[3, i + 1].Style.Fill.BackgroundColor.SetColor(ColorTranslator.FromHtml("#1A1A2E"));
                sheet.Cells[3, i + 1].Style.Font.Color.SetColor(Color.White);
                sheet.Cells[3, i + 1].Style.Font.Bold = true;
            }

            var allTableNames = dbModel.Tables.Select(t => t.TableName).ToList();
            var relatedTables = dbModel.ForeignKeys
                .Select(fk => fk.ParentTable)
                .Concat(dbModel.ForeignKeys.Select(fk => fk.ReferencedTable))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var standaloneTables = allTableNames
                .Where(t => !relatedTables.Contains(t))
                .OrderBy(t => t)
                .ToList();

            int row = 4;
            foreach (var table in dbModel.Tables.OrderBy(t => t.TableName))
            {
                var outgoing = dbModel.ForeignKeys
                    .Where(fk => string.Equals(fk.ParentTable, table.TableName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var incoming = dbModel.ForeignKeys
                    .Where(fk => string.Equals(fk.ReferencedTable, table.TableName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (outgoing.Count == 0 && incoming.Count == 0) continue;

                foreach (var fk in outgoing)
                {
                    sheet.Cells[row, 1].Value = table.TableName;
                    sheet.Cells[row, 2].Value = "connects to";
                    sheet.Cells[row, 3].Value = fk.ReferencedTable;
                    sheet.Cells[row, 4].Value = $"each {Singularize(fk.ParentTable)} belongs to one {Singularize(fk.ReferencedTable)} via {fk.ParentColumn}";
                    sheet.Cells[row, 5].Value = fk.ConstraintName;
                    row++;
                }

                foreach (var fk in incoming)
                {
                    sheet.Cells[row, 1].Value = table.TableName;
                    sheet.Cells[row, 2].Value = "referenced by";
                    sheet.Cells[row, 3].Value = fk.ParentTable;
                    sheet.Cells[row, 4].Value = $"each {Singularize(fk.ReferencedTable)} can have many {fk.ParentTable} via {fk.ParentColumn}";
                    sheet.Cells[row, 5].Value = fk.ConstraintName;
                    row++;
                }
            }

            if (standaloneTables.Count > 0)
            {
                row += 2;
                sheet.Cells[row, 1].Value = "Standalone Tables (No Relationships)";
                sheet.Cells[row, 1].Style.Font.Bold = true;
                sheet.Cells[row, 1].Style.Font.Size = 11;
                row++;

                foreach (var tbl in standaloneTables)
                {
                    sheet.Cells[row, 1].Value = tbl;
                    sheet.Cells[row, 2].Value = "Standalone";
                    sheet.Cells[row, 4].Value = "This table has no active foreign key relationships in the schema.";
                    row++;
                }
            }

            sheet.Column(1).Width = 30;
            sheet.Column(2).Width = 20;
            sheet.Column(3).Width = 30;
            sheet.Column(4).Width = 60;
            sheet.Column(5).Width = 35;
        }

        private string Singularize(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            name = name.Trim();
            if (name.EndsWith("Details", StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(0, name.Length - 1).ToLower();
            }
            if (name.EndsWith("s", StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(0, name.Length - 1).ToLower();
            }
            return name.ToLower();
        }
    }
}
