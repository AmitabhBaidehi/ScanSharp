using Newtonsoft.Json;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Management service for SharePoint 2016 to SE Migration Rules (sp2016-se-rules.json).
    /// Provides load, save, CRUD operations, and Excel export/import functionality.
    /// </summary>
    public static class SPMigrationRuleService
    {
        /// <summary>
        /// Loads all SharePoint SE migration rules from sp2016-se-rules.json.
        /// </summary>
        public static List<SPMigrationRuleModel> LoadRules(string customPath = null)
        {
            string rulesPath = string.IsNullOrEmpty(customPath) ? ScannerFactory.GetSpRulesJsonPath() : customPath;
            if (!File.Exists(rulesPath))
            {
                return new List<SPMigrationRuleModel>();
            }

            try
            {
                string json = File.ReadAllText(rulesPath);
                var config = JsonConvert.DeserializeObject<SPMigrationRulesConfiguration>(json);
                return config?.Rules ?? new List<SPMigrationRuleModel>();
            }
            catch
            {
                return new List<SPMigrationRuleModel>();
            }
        }

        /// <summary>
        /// Saves updated SharePoint SE migration rules to sp2016-se-rules.json (both AppData &amp; BaseDirectory).
        /// </summary>
        public static void SaveRules(List<SPMigrationRuleModel> rules, string customPath = null)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));

            string primaryPath = string.IsNullOrEmpty(customPath) ? ScannerFactory.GetSpRulesJsonPath() : customPath;

            var config = new SPMigrationRulesConfiguration
            {
                SchemaVersion = "1.0",
                Rules = rules.OrderBy(r => r.RuleId).ToList()
            };

            string json = JsonConvert.SerializeObject(config, Formatting.Indented);

            // Write to primary path (AppData or custom)
            File.WriteAllText(primaryPath, json);

            // Also sync to base directory resources folder if accessible
            try
            {
                string defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "sp2016-se-rules.json");
                if (File.Exists(defaultPath) && !string.Equals(primaryPath, defaultPath, StringComparison.OrdinalIgnoreCase))
                {
                    File.WriteAllText(defaultPath, json);
                }
            }
            catch
            {
                // Fail-safe
            }
        }

        /// <summary>
        /// Exports SharePoint SE Migration rules to a styled Excel workbook.
        /// </summary>
        public static void ExportToExcel(string filePath, IEnumerable<SPMigrationRuleModel> rules)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentNullException(nameof(filePath));
            if (rules == null) throw new ArgumentNullException(nameof(rules));

            var fileInfo = new FileInfo(filePath);
            if (fileInfo.Exists)
            {
                fileInfo.Delete();
            }

            using (var package = new ExcelPackage(fileInfo))
            {
                var ws = package.Workbook.Worksheets.Add("SharePoint SE Migration Rules");
                ws.View.ShowGridLines = true;

                string[] headers = new[]
                {
                    "Rule ID", "Category", "Severity", "Enabled", "Title / Name",
                    "Description", "Recommendation", "Pattern", "Base Effort (Hrs)",
                    "Effort Per Violation (Hrs)", "Fix Example", "Target File Types"
                };

                for (int col = 1; col <= headers.Length; col++)
                {
                    ws.Cells[1, col].Value = headers[col - 1];
                }

                using (var headerRange = ws.Cells[1, 1, 1, headers.Length])
                {
                    headerRange.Style.Font.Bold = true;
                    headerRange.Style.Font.Size = 11;
                    headerRange.Style.Font.Color.SetColor(Color.White);
                    headerRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    headerRange.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(27, 54, 93)); // #1B365D Navy
                    headerRange.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    headerRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    ws.Row(1).Height = 26;
                }

                int row = 2;
                var orderedRules = rules.OrderBy(r => r.RuleId).ToList();

                foreach (var item in orderedRules)
                {
                    ws.Cells[row, 1].Value = item.RuleId ?? string.Empty;
                    ws.Cells[row, 2].Value = item.Category ?? "General";
                    ws.Cells[row, 3].Value = item.Severity ?? "Medium";
                    ws.Cells[row, 4].Value = item.Enabled ? "TRUE" : "FALSE";
                    ws.Cells[row, 5].Value = item.Title ?? string.Empty;
                    ws.Cells[row, 6].Value = item.Description ?? string.Empty;
                    ws.Cells[row, 7].Value = item.Recommendation ?? string.Empty;
                    ws.Cells[row, 8].Value = item.Pattern ?? string.Empty;
                    ws.Cells[row, 9].Value = item.BaseEffortHours;
                    ws.Cells[row, 10].Value = item.EffortPerViolationHours;
                    ws.Cells[row, 11].Value = item.FixExample ?? string.Empty;
                    ws.Cells[row, 12].Value = item.FileTypes != null ? string.Join(", ", item.FileTypes) : string.Empty;

                    if (row % 2 == 1)
                    {
                        using (var rowRange = ws.Cells[row, 1, row, headers.Length])
                        {
                            rowRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                            rowRange.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(248, 250, 252));
                        }
                    }

                    ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    ws.Cells[row, 3].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    ws.Cells[row, 4].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    ws.Cells[row, 9].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
                    ws.Cells[row, 10].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;

                    ws.Row(row).Height = 22;
                    row++;
                }

                int lastRow = Math.Max(2, row - 1);
                if (lastRow >= 2)
                {
                    var severityVal = ws.DataValidations.AddListValidation($"C2:C{lastRow}");
                    severityVal.Formula.ExcelFormula = "\"Critical,High,Medium,Low,Info,Warning\"";

                    var enabledVal = ws.DataValidations.AddListValidation($"D2:D{lastRow}");
                    enabledVal.Formula.ExcelFormula = "\"TRUE,FALSE\"";
                }

                ws.Cells[1, 1, lastRow, headers.Length].AutoFitColumns();
                ws.Column(1).Width = Math.Max(ws.Column(1).Width, 14);
                ws.Column(2).Width = Math.Max(ws.Column(2).Width, 18);
                ws.Column(3).Width = Math.Max(ws.Column(3).Width, 14);
                ws.Column(4).Width = Math.Max(ws.Column(4).Width, 12);
                ws.Column(5).Width = Math.Max(ws.Column(5).Width, 30);
                ws.Column(6).Width = Math.Max(ws.Column(6).Width, 40);
                ws.Column(7).Width = Math.Max(ws.Column(7).Width, 45);
                ws.Column(8).Width = Math.Max(ws.Column(8).Width, 35);
                ws.Column(9).Width = Math.Max(ws.Column(9).Width, 16);
                ws.Column(10).Width = Math.Max(ws.Column(10).Width, 22);

                package.Save();
            }
        }

        /// <summary>
        /// Imports SharePoint SE Migration rules from an Excel spreadsheet and merges with existing rules.
        /// </summary>
        public static RuleImportResult ImportFromExcel(string filePath, IEnumerable<SPMigrationRuleModel> existingRules)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Excel file not found", filePath);

            var result = new RuleImportResult();
            var importedItems = new List<SPMigrationRuleModel>();
            var existingMap = (existingRules ?? Enumerable.Empty<SPMigrationRuleModel>())
                .Where(r => !string.IsNullOrWhiteSpace(r.RuleId))
                .ToDictionary(r => r.RuleId.Trim(), r => r, StringComparer.OrdinalIgnoreCase);

            var knownCategories = new HashSet<string>(
                existingMap.Values.Select(r => r.Category).Where(c => !string.IsNullOrWhiteSpace(c)),
                StringComparer.OrdinalIgnoreCase);

            using (var package = new ExcelPackage(new FileInfo(filePath)))
            {
                var ws = package.Workbook.Worksheets.FirstOrDefault(w => w.Name.Contains("SharePoint"))
                      ?? package.Workbook.Worksheets.FirstOrDefault();

                if (ws == null || ws.Dimension == null)
                {
                    throw new InvalidOperationException("No valid worksheet found in Excel file.");
                }

                int rowCount = ws.Dimension.Rows;
                if (rowCount < 2)
                {
                    throw new InvalidOperationException("The selected Excel file contains no rule data rows.");
                }

                int colRuleId = 1, colCategory = 2, colSeverity = 3, colEnabled = 4;
                int colTitle = 5, colDesc = 6, colRec = 7, colPattern = 8;
                int colBaseEffort = 9, colViolationEffort = 10, colFix = 11, colFileTypes = 12;

                int totalCols = ws.Dimension.Columns;
                for (int col = 1; col <= totalCols; col++)
                {
                    string header = ws.Cells[1, col].Text?.Trim()?.ToLowerInvariant() ?? "";
                    if (header.Contains("rule id") || header.Contains("ruleid")) colRuleId = col;
                    else if (header.Contains("category")) colCategory = col;
                    else if (header.Contains("severity")) colSeverity = col;
                    else if (header.Contains("enable")) colEnabled = col;
                    else if (header.Contains("title") || header.Contains("name")) colTitle = col;
                    else if (header.Contains("desc")) colDesc = col;
                    else if (header.Contains("rec")) colRec = col;
                    else if (header.Contains("pattern")) colPattern = col;
                    else if (header.Contains("base effort")) colBaseEffort = col;
                    else if (header.Contains("violation effort")) colViolationEffort = col;
                    else if (header.Contains("fix")) colFix = col;
                    else if (header.Contains("file type")) colFileTypes = col;
                }

                var importedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int row = 2; row <= rowCount; row++)
                {
                    string ruleId = ws.Cells[row, colRuleId].Text?.Trim();
                    if (string.IsNullOrWhiteSpace(ruleId)) continue;

                    string category = ws.Cells[row, colCategory].Text?.Trim();
                    if (string.IsNullOrWhiteSpace(category)) category = "General";

                    string severity = ws.Cells[row, colSeverity].Text?.Trim();
                    if (string.IsNullOrWhiteSpace(severity)) severity = "Medium";

                    string enabledText = ws.Cells[row, colEnabled].Text?.Trim() ?? "TRUE";
                    bool isEnabled = !enabledText.Equals("FALSE", StringComparison.OrdinalIgnoreCase)
                                 && !enabledText.Equals("0", StringComparison.OrdinalIgnoreCase)
                                 && !enabledText.Equals("NO", StringComparison.OrdinalIgnoreCase)
                                 && !enabledText.Equals("DISABLED", StringComparison.OrdinalIgnoreCase);

                    string title = ws.Cells[row, colTitle].Text?.Trim() ?? "";
                    string desc = ws.Cells[row, colDesc].Text?.Trim() ?? "";
                    string rec = ws.Cells[row, colRec].Text?.Trim() ?? "";
                    string pattern = ws.Cells[row, colPattern].Text?.Trim() ?? "";

                    double baseEffort = 4.0;
                    double.TryParse(ws.Cells[row, colBaseEffort].Text?.Trim(), out baseEffort);

                    double violationEffort = 0.5;
                    double.TryParse(ws.Cells[row, colViolationEffort].Text?.Trim(), out violationEffort);

                    string fixExample = ws.Cells[row, colFix].Text?.Trim() ?? "";
                    string fileTypesText = ws.Cells[row, colFileTypes].Text?.Trim() ?? "";
                    var fileTypes = fileTypesText.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                                                .Select(f => f.Trim().ToLower())
                                                .ToList();

                    var item = new SPMigrationRuleModel
                    {
                        RuleId = ruleId,
                        Category = category,
                        Severity = severity,
                        Enabled = isEnabled,
                        Title = title,
                        Description = desc,
                        Recommendation = rec,
                        Pattern = pattern,
                        BaseEffortHours = baseEffort,
                        EffortPerViolationHours = violationEffort,
                        FixExample = fixExample,
                        FileTypes = fileTypes
                    };

                    importedItems.Add(item);
                    importedIds.Add(ruleId);

                    if (existingMap.ContainsKey(ruleId))
                    {
                        result.UpdatedCount++;
                    }
                    else
                    {
                        result.AddedCount++;
                    }

                    if (!knownCategories.Contains(category) && !result.NewCategories.Contains(category, StringComparer.OrdinalIgnoreCase))
                    {
                        result.NewCategories.Add(category);
                        knownCategories.Add(category);
                    }
                }

                foreach (var kvp in existingMap)
                {
                    if (!importedIds.Contains(kvp.Key))
                    {
                        result.RemovedOrDisabledCount++;
                    }
                }

                result.TotalImported = importedItems.Count;
                return result;
            }
        }
    }
}
