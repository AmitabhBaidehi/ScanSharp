using OfficeOpenXml;
using OfficeOpenXml.DataValidation;
using OfficeOpenXml.Style;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Data transfer item representing a rule definition in the Excel Inventory.
    /// </summary>
    public class RuleInventoryItem
    {
        public string RuleId { get; set; } = string.Empty;
        public string RuleType { get; set; } = "Code"; // "Code" or "SQL"
        public string Category { get; set; } = "General";
        public string Severity { get; set; } = "Medium";
        public bool IsEnabled { get; set; } = true;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Recommendation { get; set; } = string.Empty;
        public string PatternOrFixExample { get; set; } = string.Empty;
    }

    /// <summary>
    /// Result payload returned from importing an Excel rule inventory.
    /// </summary>
    public class RuleImportResult
    {
        public int TotalImported { get; set; }
        public int AddedCount { get; set; }
        public int UpdatedCount { get; set; }
        public int RemovedOrDisabledCount { get; set; }
        public List<string> NewCategories { get; set; } = new List<string>();
        public List<RuleInventoryItem> FinalRules { get; set; } = new List<RuleInventoryItem>();
    }

    /// <summary>
    /// Excel Export and Import manager for ScanSharp rule inventory (C# & SQL rules).
    /// </summary>
    public static class RuleInventoryExcelService
    {
        /// <summary>
        /// Exports all active and custom rules (both Code & SQL) to a professionally styled Excel workbook.
        /// </summary>
        public static void ExportRulesToExcel(string filePath, IEnumerable<RuleInventoryItem> rules)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentNullException(nameof(filePath));

            var fileInfo = new FileInfo(filePath);
            if (fileInfo.Exists)
            {
                fileInfo.Delete();
            }

            using (var package = new ExcelPackage(fileInfo))
            {
                var ws = package.Workbook.Worksheets.Add("Rules Inventory");
                ws.View.ShowGridLines = true;

                // Headers
                string[] headers = new[]
                {
                    "Rule ID", "Rule Type", "Category", "Severity", "Enabled",
                    "Name / Title", "Description", "Recommendation", "Pattern / Fix Example"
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
                var orderedRules = rules.OrderBy(r => r.RuleType).ThenBy(r => r.RuleId).ToList();

                foreach (var item in orderedRules)
                {
                    ws.Cells[row, 1].Value = item.RuleId ?? string.Empty;
                    ws.Cells[row, 2].Value = string.IsNullOrWhiteSpace(item.RuleType) ? (item.RuleId.StartsWith("SR", StringComparison.OrdinalIgnoreCase) ? "SQL" : "Code") : item.RuleType;
                    ws.Cells[row, 3].Value = item.Category ?? "General";
                    ws.Cells[row, 4].Value = item.Severity ?? "Medium";
                    ws.Cells[row, 5].Value = item.IsEnabled ? "TRUE" : "FALSE";
                    ws.Cells[row, 6].Value = item.Name ?? string.Empty;
                    ws.Cells[row, 7].Value = item.Description ?? string.Empty;
                    ws.Cells[row, 8].Value = item.Recommendation ?? string.Empty;
                    ws.Cells[row, 9].Value = item.PatternOrFixExample ?? string.Empty;

                    // Alternating background
                    if (row % 2 == 1)
                    {
                        using (var rowRange = ws.Cells[row, 1, row, headers.Length])
                        {
                            rowRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                            rowRange.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(248, 250, 252)); // Light slate
                        }
                    }

                    // Alignment
                    ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    ws.Cells[row, 2].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    ws.Cells[row, 4].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    ws.Cells[row, 5].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

                    ws.Row(row).Height = 22;
                    row++;
                }

                int lastRow = Math.Max(2, row - 1);

                // Add Data Validation Dropdowns in Excel
                if (lastRow >= 2)
                {
                    var ruleTypeVal = ws.DataValidations.AddListValidation($"B2:B{lastRow}");
                    ruleTypeVal.Formula.ExcelFormula = "\"Code,SQL\"";

                    var severityVal = ws.DataValidations.AddListValidation($"D2:D{lastRow}");
                    severityVal.Formula.ExcelFormula = "\"Critical,High,Medium,Low,Info,Warning\"";

                    var enabledVal = ws.DataValidations.AddListValidation($"E2:E{lastRow}");
                    enabledVal.Formula.ExcelFormula = "\"TRUE,FALSE\"";
                }

                // AutoFit columns
                ws.Cells[1, 1, lastRow, headers.Length].AutoFitColumns();
                ws.Column(1).Width = Math.Max(ws.Column(1).Width, 14);
                ws.Column(2).Width = Math.Max(ws.Column(2).Width, 14);
                ws.Column(3).Width = Math.Max(ws.Column(3).Width, 18);
                ws.Column(4).Width = Math.Max(ws.Column(4).Width, 14);
                ws.Column(5).Width = Math.Max(ws.Column(5).Width, 12);
                ws.Column(6).Width = Math.Max(ws.Column(6).Width, 25);
                ws.Column(7).Width = Math.Max(ws.Column(7).Width, 40);
                ws.Column(8).Width = Math.Max(ws.Column(8).Width, 45);
                ws.Column(9).Width = Math.Max(ws.Column(9).Width, 40);

                package.Save();
            }
        }

        /// <summary>
        /// Imports and synchronizes rules from an updated Excel spreadsheet.
        /// Handles RuleId matching, updates, new additions, rule deletions/disabling, and new category discovery.
        /// </summary>
        public static RuleImportResult ImportRulesFromExcel(string filePath, IEnumerable<RuleInventoryItem> existingRules)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Excel file not found", filePath);

            var result = new RuleImportResult();
            var importedItems = new List<RuleInventoryItem>();
            var existingMap = (existingRules ?? Enumerable.Empty<RuleInventoryItem>())
                .Where(r => !string.IsNullOrWhiteSpace(r.RuleId))
                .ToDictionary(r => r.RuleId.Trim(), r => r, StringComparer.OrdinalIgnoreCase);

            var knownCategories = new HashSet<string>(
                existingMap.Values.Select(r => r.Category).Where(c => !string.IsNullOrWhiteSpace(c)),
                StringComparer.OrdinalIgnoreCase);

            using (var package = new ExcelPackage(new FileInfo(filePath)))
            {
                var ws = package.Workbook.Worksheets.FirstOrDefault(w => w.Name == "Rules Inventory") 
                      ?? package.Workbook.Worksheets.FirstOrDefault();

                if (ws == null || ws.Dimension == null)
                {
                    throw new InvalidOperationException("No valid worksheet or data found in the selected Excel file.");
                }

                int rowCount = ws.Dimension.Rows;
                if (rowCount < 2)
                {
                    throw new InvalidOperationException("The selected Excel file contains no rule data rows.");
                }

                // Default column mapping (1-based)
                int colRuleId = 1, colRuleType = 2, colCategory = 3, colSeverity = 4, colEnabled = 5;
                int colName = 6, colDesc = 7, colRec = 8, colPattern = 9;

                // Dynamically detect column headers if available
                int totalCols = ws.Dimension.Columns;
                for (int col = 1; col <= totalCols; col++)
                {
                    string header = ws.Cells[1, col].Text?.Trim()?.ToLowerInvariant() ?? "";
                    if (header.Contains("rule id") || header.Contains("ruleid")) colRuleId = col;
                    else if (header.Contains("type")) colRuleType = col;
                    else if (header.Contains("category")) colCategory = col;
                    else if (header.Contains("severity")) colSeverity = col;
                    else if (header.Contains("enable")) colEnabled = col;
                    else if (header.Contains("name") || header.Contains("title")) colName = col;
                    else if (header.Contains("desc")) colDesc = col;
                    else if (header.Contains("rec")) colRec = col;
                    else if (header.Contains("pattern") || header.Contains("fix")) colPattern = col;
                }

                var importedRuleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int row = 2; row <= rowCount; row++)
                {
                    string ruleId = ws.Cells[row, colRuleId].Text?.Trim();
                    if (string.IsNullOrWhiteSpace(ruleId)) continue;

                    string ruleType = ws.Cells[row, colRuleType].Text?.Trim();
                    if (string.IsNullOrWhiteSpace(ruleType))
                    {
                        ruleType = ruleId.StartsWith("SR", StringComparison.OrdinalIgnoreCase) ? "SQL" : "Code";
                    }

                    string category = ws.Cells[row, colCategory].Text?.Trim();
                    if (string.IsNullOrWhiteSpace(category)) category = "General";

                    string severity = ws.Cells[row, colSeverity].Text?.Trim();
                    if (string.IsNullOrWhiteSpace(severity)) severity = "Medium";

                    string enabledText = ws.Cells[row, colEnabled].Text?.Trim() ?? "TRUE";
                    bool isEnabled = !enabledText.Equals("FALSE", StringComparison.OrdinalIgnoreCase) 
                                 && !enabledText.Equals("0", StringComparison.OrdinalIgnoreCase)
                                 && !enabledText.Equals("NO", StringComparison.OrdinalIgnoreCase)
                                 && !enabledText.Equals("DISABLED", StringComparison.OrdinalIgnoreCase);

                    string name = ws.Cells[row, colName].Text?.Trim() ?? "";
                    string desc = ws.Cells[row, colDesc].Text?.Trim() ?? "";
                    string rec = ws.Cells[row, colRec].Text?.Trim() ?? "";
                    string pattern = ws.Cells[row, colPattern].Text?.Trim() ?? "";

                    var item = new RuleInventoryItem
                    {
                        RuleId = ruleId,
                        RuleType = ruleType,
                        Category = category,
                        Severity = severity,
                        IsEnabled = isEnabled,
                        Name = name,
                        Description = desc,
                        Recommendation = rec,
                        PatternOrFixExample = pattern
                    };

                    importedItems.Add(item);
                    importedRuleIds.Add(ruleId);

                    if (existingMap.TryGetValue(ruleId, out var existing))
                    {
                        result.UpdatedCount++;
                    }
                    else
                    {
                        result.AddedCount++;
                    }

                    // Check for newly introduced category
                    if (!knownCategories.Contains(category) &&
                        !result.NewCategories.Contains(category, StringComparer.OrdinalIgnoreCase))
                    {
                        result.NewCategories.Add(category);
                        knownCategories.Add(category);
                    }
                }

                // Handle rules removed/deleted from the imported Excel file
                foreach (var kvp in existingMap)
                {
                    if (!importedRuleIds.Contains(kvp.Key))
                    {
                        result.RemovedOrDisabledCount++;
                        // Built-in / existing rules missing in Excel are preserved in final inventory but marked Disabled
                        var disabledItem = kvp.Value;
                        disabledItem.IsEnabled = false;
                        importedItems.Add(disabledItem);
                    }
                }

                result.TotalImported = importedItems.Count;
                result.FinalRules = importedItems;
            }

            return result;
        }
    }
}
