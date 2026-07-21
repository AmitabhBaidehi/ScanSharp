using iTextSharp.text;
using iTextSharp.text.pdf;
using ScanSharp.Core.Models;
using System;
using System.IO;
using System.Linq;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Generates a detailed PDF code-review report using iTextSharp.
    /// Compatible with .NET Framework 4.8.
    /// </summary>
    public class PdfReportGenerator
    {
        // ── String length limits (no issue count cap — SplitLate=false handles perf) ──
        private const int MaxSnippetLineLen = 200;
        private const int MaxDescriptionLen = 600;

        // ── Colors ───────────────────────────────────────────────────────────────
        private static readonly BaseColor ColorDarkGrey  = new BaseColor(0x2D, 0x2D, 0x2D);
        private static readonly BaseColor ColorOrange    = new BaseColor(0xF9, 0x73, 0x16);
        private static readonly BaseColor ColorWhite     = BaseColor.WHITE;
        private static readonly BaseColor ColorLightGrey = new BaseColor(0xF5, 0xF5, 0xF5);
        private static readonly BaseColor ColorCodeBg    = new BaseColor(0x1E, 0x1E, 0x1E);
        private static readonly BaseColor ColorCodeText  = new BaseColor(0xD4, 0xD4, 0xD4);
        private static readonly BaseColor ColorCritical  = new BaseColor(0xDC, 0x26, 0x26);
        private static readonly BaseColor ColorHigh      = new BaseColor(0xEA, 0x58, 0x0C);
        private static readonly BaseColor ColorMedium    = new BaseColor(0xCA, 0x8A, 0x04);
        private static readonly BaseColor ColorLow       = new BaseColor(0x6B, 0x72, 0x80);

        // ── Fonts ────────────────────────────────────────────────────────────────
        private Font _titleFont;
        private Font _headingFont;
        private Font _bodyFont;
        private Font _smallFont;
        private Font _codeFont;
        private Font _whiteHeadingFont;
        private Font _whiteTitleFont;

        // ─────────────────────────────────────────────────────────────────────────
        // PUBLIC ENTRY POINT
        // ─────────────────────────────────────────────────────────────────────────

        public void Generate(ScanResult scanResult, string outputPath, IProgress<int> progress = null)
        {
            if (scanResult == null) throw new ArgumentNullException(nameof(scanResult));
            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentException("Output path must not be empty.", nameof(outputPath));

            var filteredIssues = scanResult.Issues.Where(i => !i.IsSuppressed).ToList();
            var filteredScanResult = new ScanResult
            {
                Solution = scanResult.Solution,
                Issues = filteredIssues,
                Errors = scanResult.Errors,
                Summary = scanResult.Summary,
                Score = scanResult.Score,
                ScanDuration = scanResult.ScanDuration,
                ScanDate = scanResult.ScanDate,
                DuplicateBlocks = scanResult.DuplicateBlocks
            };
            scanResult = filteredScanResult;

            progress?.Report(0);
            InitFonts();

            var document = new Document(PageSize.A4, 30f, 30f, 30f, 30f);

            // Use 'using' so the FileStream is always closed even if an exception occurs
            using (var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
            {
                PdfWriter.GetInstance(document, fs);
                document.Open();

                try
                {
                    AddCoverPage(document, scanResult);
                    progress?.Report(15);

                    document.NewPage();
                    AddScanSummary(document, scanResult);
                    progress?.Report(35);

                    document.NewPage();
                    AddIssueSummaryTable(document, scanResult);
                    progress?.Report(50);

                    document.NewPage();
                    AddDetailedIssues(document, scanResult, progress);
                    progress?.Report(70);

                    document.NewPage();
                    AddDuplicateCodeSection(document, scanResult);
                    progress?.Report(85);

                    document.NewPage();
                    AddQualityScore(document, scanResult);
                }
                finally
                {
                    // Always close the document — this is what flushes the bytes to disk
                    if (document.IsOpen())
                        document.Close();
                }
            }

            progress?.Report(100);
        }

        private void InitFonts()
        {
            _titleFont        = new Font(Font.FontFamily.HELVETICA, 28f, Font.BOLD,   ColorDarkGrey);
            _headingFont      = new Font(Font.FontFamily.HELVETICA, 12f, Font.BOLD,   ColorDarkGrey);
            _bodyFont         = new Font(Font.FontFamily.HELVETICA,  9f, Font.NORMAL, ColorDarkGrey);
            _smallFont        = new Font(Font.FontFamily.HELVETICA,  8f, Font.NORMAL, BaseColor.GRAY);
            _codeFont         = new Font(Font.FontFamily.COURIER,    8f, Font.NORMAL, ColorCodeText);
            _whiteHeadingFont = new Font(Font.FontFamily.HELVETICA, 10f, Font.BOLD,   ColorWhite);
            _whiteTitleFont   = new Font(Font.FontFamily.HELVETICA, 13f, Font.BOLD,   ColorWhite);
        }

        // ── COVER PAGE ────────────────────────────────────────────────────────────

        private void AddCoverPage(Document doc, ScanResult result)
        {
            var spacer = new Paragraph(" ") { SpacingBefore = 60f };
            doc.Add(spacer);

            AddOrangeLine(doc);

            var title = new Paragraph("CODE REVIEW REPORT\n", _titleFont)
            {
                Alignment    = Element.ALIGN_LEFT,
                SpacingBefore = 30f,
                SpacingAfter  = 20f
            };
            doc.Add(title);

            var infoTable = new PdfPTable(2);
            infoTable.WidthPercentage      = 70f;
            infoTable.SetWidths(new float[] { 1f, 2f });
            infoTable.HorizontalAlignment  = Element.ALIGN_LEFT;
            infoTable.SpacingAfter         = 30f;

            string solutionName = (result.Solution != null) ? result.Solution.SolutionName : "N/A";
            string totalIssues  = (result.Summary  != null) ? result.Summary.TotalIssuesFound.ToString() : "0";

            AddInfoRow(infoTable, "Project",      solutionName);
            AddInfoRow(infoTable, "Scan Date",    result.ScanDate.ToString("dd MMMM yyyy"));
            AddInfoRow(infoTable, "Generated By", "ScanSharp v1.0");
            AddInfoRow(infoTable, "Total Issues", totalIssues);
            doc.Add(infoTable);

            AddOrangeLine(doc);

            var footer = new Paragraph("\nCONFIDENTIAL — INTERNAL USE ONLY\n", _smallFont)
            {
                Alignment    = Element.ALIGN_CENTER,
                SpacingBefore = 15f
            };
            doc.Add(footer);
        }

        // ── SCAN SUMMARY ──────────────────────────────────────────────────────────

        private void AddScanSummary(Document doc, ScanResult result)
        {
            AddSectionHeader(doc, "SCAN SUMMARY");

            var summary = result.Summary;
            if (summary == null) return;

            // Stat cards row
            var statsTable = new PdfPTable(4);
            statsTable.WidthPercentage = 100f;
            statsTable.SpacingAfter    = 20f;

            AddStatCard(statsTable, "Total Projects", summary.TotalProjects.ToString());
            AddStatCard(statsTable, "Files Scanned",  summary.TotalFilesScanned.ToString());
            AddStatCard(statsTable, "Issues Found",   summary.TotalIssuesFound.ToString());
            AddStatCard(statsTable, "Scan Duration",  FormatDuration(result.ScanDuration));
            doc.Add(statsTable);

            // Category breakdown
            AddSectionSubHeader(doc, "Issue Breakdown by Category");

            var table = new PdfPTable(6);
            table.WidthPercentage = 100f;
            table.SetWidths(new float[] { 3f, 1f, 1f, 1f, 1f, 1f });
            table.SpacingAfter    = 15f;
            table.SplitLate       = false;

            foreach (var h in new[] { "Category", "Total", "Critical", "High", "Medium", "Low" })
            {
                var cell = new PdfPCell(new Phrase(h, _whiteHeadingFont));
                cell.BackgroundColor = ColorDarkGrey;
                cell.Padding         = 6f;
                table.AddCell(cell);
            }

            bool alternate = false;
            AddBreakdownRowForCategory(table, "Security",      summary.SecurityIssues,      result, ref alternate);
            AddBreakdownRowForCategory(table, "Performance",   summary.PerformanceIssues,   result, ref alternate);
            AddBreakdownRowForCategory(table, "Documentation", summary.DocumentationIssues, result, ref alternate);
            AddBreakdownRowForCategory(table, "Naming",        summary.NamingIssues,        result, ref alternate);
            AddBreakdownRowForCategory(table, "Complexity",    summary.ComplexityIssues,    result, ref alternate);
            AddBreakdownRowForCategory(table, "Dead Code",     summary.DeadCodeIssues,      result, ref alternate);
            AddBreakdownRowForCategory(table, "ASP.NET",       summary.AspNetIssues,        result, ref alternate);
            AddBreakdownRowForCategory(table, "SharePoint",    summary.SharePointIssues,    result, ref alternate);
            AddBreakdownRowForCategory(table, "JavaScript",    summary.JavaScriptIssues,    result, ref alternate);
            AddBreakdownRowForCategory(table, "CSS",           summary.CssIssues,           result, ref alternate);
            AddBreakdownRowForCategory(table, "Config",        summary.ConfigIssues,        result, ref alternate);

            doc.Add(table);
        }

        private void AddBreakdownRowForCategory(
            PdfPTable table, string label, int count, ScanResult result, ref bool alternate)
        {
            var bg     = alternate ? ColorLightGrey : ColorWhite;
            var issues = result.Issues.Where(
                i => i.IssueType.Equals(label, StringComparison.OrdinalIgnoreCase)).ToList();

            AddBreakdownRow(table, label, count,
                issues.Count(i => i.Severity == Severity.Critical),
                issues.Count(i => i.Severity == Severity.High),
                issues.Count(i => i.Severity == Severity.Medium),
                issues.Count(i => i.Severity == Severity.Low),
                bg);
            alternate = !alternate;
        }

        // ── ISSUE SUMMARY TABLE ───────────────────────────────────────────────────

        private void AddIssueSummaryTable(Document doc, ScanResult result)
        {
            AddSectionHeader(doc, "ISSUE SUMMARY");

            var allIssues = result.Issues.OrderByDescending(i => i.Severity).ToList();
            int total = allIssues.Count;
            int renderLimit = 5000;
            int countToRender = Math.Min(total, renderLimit);

            if (total > renderLimit)
            {
                var warningPara = new Paragraph(
                    $"NOTICE: The scan found {total} issues. The summary table is capped at the first {renderLimit} most severe issues to preserve document readability. The full list is available inside the ScanSharp user interface.",
                    new Font(Font.FontFamily.HELVETICA, 10f, Font.ITALIC, ColorOrange))
                {
                    SpacingAfter = 10f
                };
                doc.Add(warningPara);
            }

            var table = new PdfPTable(5);
            table.WidthPercentage = 100f;
            table.SetWidths(new float[] { 1.2f, 3f, 2f, 3f, 0.8f });
            table.SpacingAfter    = 10f;
            table.SplitLate       = false;

            foreach (var h in new[] { "Rule", "Description", "File", "Method", "Line" })
            {
                var cell = new PdfPCell(new Phrase(h, _whiteHeadingFont));
                cell.BackgroundColor = ColorDarkGrey;
                cell.Padding         = 5f;
                table.AddCell(cell);
            }

            bool alt = false;
            for (int idx = 0; idx < countToRender; idx++)
            {
                var issue = allIssues[idx];
                try
                {
                    var bg = alt ? ColorLightGrey : ColorWhite;

                    var ruleCell = new PdfPCell(
                        new Phrase(Truncate(issue.RuleId, 10), _bodyFont));
                    ruleCell.BackgroundColor = GetSeverityColor(issue.Severity);
                    ruleCell.Padding          = 4f;
                    table.AddCell(ruleCell);

                    AddTableCell(table, Truncate(issue.Description,  80),          bg);
                    AddTableCell(table, Truncate(issue.FileName,      40),          bg);
                    AddTableCell(table, Truncate(issue.MethodName,    30) ?? "N/A", bg);
                    AddTableCell(table, issue.LineNumber.ToString(),                bg);
                    alt = !alt;
                }
                catch
                {
                    // Skip a bad row rather than aborting the whole table
                }
            }

            doc.Add(table);
        }

        // ── DETAILED ISSUES ───────────────────────────────────────────────────────

        private void AddDetailedIssues(Document doc, ScanResult result, IProgress<int> progress)
        {
            AddSectionHeader(doc, "DETAILED ISSUE REPORT");

            var allIssues   = result.Issues.OrderByDescending(i => i.Severity).ToList();
            int total       = allIssues.Count;
            int renderLimit = 5000;
            int countToRender = Math.Min(total, renderLimit);

            if (total > renderLimit)
            {
                var warningPara = new Paragraph(
                    $"NOTICE: The scan found {total} issues. The detailed issue section is capped at the first {renderLimit} most severe issues to preserve document readability and stability. All {total} issues are accessible in the ScanSharp interactive user interface.",
                    new Font(Font.FontFamily.HELVETICA, 10f, Font.ITALIC, ColorOrange))
                {
                    SpacingAfter = 15f
                };
                doc.Add(warningPara);
            }

            int baseProgress = 60;

            for (int idx = 0; idx < countToRender; idx++)
            {
                try
                {
                    AddIssueBlock(doc, allIssues[idx]);
                }
                catch
                {
                    // A single malformed issue is skipped — rest continue rendering
                }

                // Report incremental progress from 60% → 90% as issues render
                if (progress != null && countToRender > 0)
                {
                    int pct = baseProgress + (int)((idx + 1.0) / countToRender * 30);
                    progress.Report(pct);
                }
            }
        }

        private void AddIssueBlock(Document doc, CodeIssue issue)
        {
            // ── Header row (Rule ID + severity badge) ─────────────────────────────
            var headerTable = new PdfPTable(2);
            headerTable.WidthPercentage = 100f;
            headerTable.SetWidths(new float[] { 5f, 1f });
            headerTable.SpacingBefore   = 10f;
            headerTable.SplitLate       = false;

            string titleText = "[" + issue.RuleId + "]  " + Truncate(issue.Description, 120);

            var titleCell = new PdfPCell(new Phrase(titleText, _whiteTitleFont));
            titleCell.BackgroundColor = ColorOrange;
            titleCell.Padding          = 7f;
            titleCell.Border           = Rectangle.NO_BORDER;
            headerTable.AddCell(titleCell);

            var sevCell = new PdfPCell(new Phrase(issue.Severity.ToString().ToUpper(), _whiteHeadingFont));
            sevCell.BackgroundColor     = GetSeverityColor(issue.Severity);
            sevCell.Padding             = 7f;
            sevCell.HorizontalAlignment = Element.ALIGN_CENTER;
            sevCell.VerticalAlignment   = Element.ALIGN_MIDDLE;
            sevCell.Border              = Rectangle.NO_BORDER;
            headerTable.AddCell(sevCell);
            doc.Add(headerTable);

            // ── Info grid ─────────────────────────────────────────────────────────
            var infoTable = new PdfPTable(4);
            infoTable.WidthPercentage = 100f;
            infoTable.SetWidths(new float[] { 1f, 3f, 1f, 3f });
            infoTable.SplitLate       = false;

            AddInfoRow(infoTable, "File",    Truncate(issue.FileName, 50));
            AddInfoRow(infoTable, "Project", Truncate(issue.ProjectName, 50) ?? "N/A");
            AddInfoRow(infoTable, "Method",
                string.IsNullOrEmpty(issue.MethodName) ? "N/A" : Truncate(issue.MethodName, 40));
            AddInfoRow(infoTable, "Line", issue.LineNumber.ToString());
            doc.Add(infoTable);

            // ── Description + Recommendation ──────────────────────────────────────
            AddSubSection(doc, "DESCRIPTION",    issue.Description);
            AddSubSection(doc, "RECOMMENDATION", issue.Recommendation);
            if (issue.HasSpecificSuggestedFix)
            {
                AddSubSection(doc, "SUGGESTED FIX",  issue.SuggestedFix);
            }

            // ── Code snippet (optional) ───────────────────────────────────────────
            if (issue.CodeSnippet != null && issue.CodeSnippet.Length > 0)
            {
                AddCodeSnippet(doc, issue);
            }
        }

        private void AddCodeSnippet(Document doc, CodeIssue issue)
        {
            var label = new Paragraph("CODE", _headingFont) { SpacingBefore = 4f, SpacingAfter = 2f };
            doc.Add(label);

            var codeTable = new PdfPTable(1);
            codeTable.WidthPercentage = 100f;
            codeTable.SpacingAfter    = 8f;
            codeTable.SplitLate       = false;

            int startLine = Math.Max(1, issue.LineNumber - issue.SnippetHighlightLine);

            for (int i = 0; i < issue.CodeSnippet.Length; i++)
            {
                bool   isHighlight = (i == issue.SnippetHighlightLine);
                string lineNum     = (startLine + i).ToString().PadLeft(4);
                string marker      = isHighlight ? ">" : " ";

                // Truncate very long lines to prevent iTextSharp layout stalls
                string lineContent = Truncate(issue.CodeSnippet[i], MaxSnippetLineLen);
                string lineText    = lineNum + marker + " " + lineContent;

                var lineFont = isHighlight
                    ? new Font(Font.FontFamily.COURIER, 8f, Font.BOLD,   ColorDarkGrey)
                    : new Font(Font.FontFamily.COURIER, 8f, Font.NORMAL, ColorCodeText);

                var cell = new PdfPCell(new Phrase(lineText, lineFont));
                cell.BackgroundColor = isHighlight ? ColorOrange : ColorCodeBg;
                cell.Padding          = 2f;
                cell.Border           = Rectangle.NO_BORDER;
                cell.NoWrap           = true;   // Prevents costly word-wrap on code lines
                codeTable.AddCell(cell);
            }

            doc.Add(codeTable);
        }

        // ── QUALITY SCORE ─────────────────────────────────────────────────────────

        private void AddQualityScore(Document doc, ScanResult result)
        {
            AddSectionHeader(doc, "CODE QUALITY SCORE");

            if (result.Score == null) return;

            var scoreFont = new Font(Font.FontFamily.HELVETICA, 48f, Font.BOLD, ColorOrange);
            var score = new Paragraph(result.Score.OverallScore.ToString("F0") + "%\n", scoreFont)
            {
                Alignment    = Element.ALIGN_CENTER,
                SpacingBefore = 15f,
                SpacingAfter  = 5f
            };
            doc.Add(score);

            var gradeFont = new Font(Font.FontFamily.HELVETICA, 16f, Font.BOLD, ColorDarkGrey);
            var grade = new Paragraph(
                "Grade: " + result.Score.Grade + "  —  " + result.Score.Label + "\n", gradeFont)
            {
                Alignment   = Element.ALIGN_CENTER,
                SpacingAfter = 20f
            };
            doc.Add(grade);

            if (result.Score.ProjectScores != null && result.Score.ProjectScores.Count > 0)
            {
                AddSectionSubHeader(doc, "Per-Project Scores");

                var table = new PdfPTable(3);
                table.WidthPercentage     = 80f;
                table.HorizontalAlignment = Element.ALIGN_CENTER;
                table.SetWidths(new float[] { 4f, 2f, 1f });
                table.SpacingAfter        = 15f;
                table.SplitLate           = false;

                foreach (var h in new[] { "Project", "Score", "Grade" })
                {
                    var cell = new PdfPCell(new Phrase(h, _whiteHeadingFont));
                    cell.BackgroundColor = ColorDarkGrey;
                    cell.Padding         = 7f;
                    table.AddCell(cell);
                }

                bool alt = false;
                foreach (var kvp in result.Score.ProjectScores)
                {
                    var bg = alt ? ColorLightGrey : ColorWhite;
                    double ps = kvp.Value;
                    string pg = ps >= 90 ? "A" : ps >= 80 ? "B" : ps >= 70 ? "C" : ps >= 60 ? "D" : "F";

                    AddTableCell(table, Truncate(kvp.Key, 60), bg);
                    AddTableCell(table, ps.ToString("F0") + "%", bg);
                    AddTableCell(table, pg, bg);
                    alt = !alt;
                }

                doc.Add(table);
            }

            var note = new Paragraph(
                "Score calculated based on issue severity weighted across total file count.",
                _smallFont) { Alignment = Element.ALIGN_CENTER };
            doc.Add(note);
        }

        // ── HELPERS ───────────────────────────────────────────────────────────────

        private void AddOrangeLine(Document doc)
        {
            var line = new PdfPTable(1) { WidthPercentage = 100f, SpacingAfter = 8f };
            var cell = new PdfPCell(new Phrase(" "))
            {
                BackgroundColor = ColorOrange,
                FixedHeight     = 4f,
                Border          = Rectangle.NO_BORDER
            };
            line.AddCell(cell);
            doc.Add(line);
        }

        private void AddSectionHeader(Document doc, string title)
        {
            var table = new PdfPTable(1)
            {
                WidthPercentage = 100f,
                SpacingBefore   = 8f,
                SpacingAfter    = 12f
            };
            var cell = new PdfPCell(new Phrase(title, _whiteTitleFont))
            {
                BackgroundColor = ColorOrange,
                Padding          = 9f,
                Border           = Rectangle.NO_BORDER
            };
            table.AddCell(cell);
            doc.Add(table);
        }

        private void AddSectionSubHeader(Document doc, string title)
        {
            var p = new Paragraph(title, _headingFont) { SpacingBefore = 8f, SpacingAfter = 5f };
            doc.Add(p);
        }

        private void AddSubSection(Document doc, string label, string text)
        {
            var heading = new Paragraph(label, _headingFont) { SpacingBefore = 5f, SpacingAfter = 2f };
            doc.Add(heading);

            var body = new Paragraph(
                Truncate(text ?? "N/A", MaxDescriptionLen), _bodyFont) { SpacingAfter = 5f };
            doc.Add(body);
        }

        private void AddStatCard(PdfPTable table, string label, string value)
        {
            // Flat two-row card — no nested table to avoid iTextSharp layout overhead
            var outer = new PdfPTable(1);
            outer.WidthPercentage = 100f;

            var lCell = new PdfPCell(new Phrase(label, _smallFont))
            {
                BackgroundColor     = ColorLightGrey,
                Padding             = 5f,
                Border              = Rectangle.NO_BORDER,
                HorizontalAlignment = Element.ALIGN_CENTER
            };
            outer.AddCell(lCell);

            var valFont = new Font(Font.FontFamily.HELVETICA, 20f, Font.BOLD, ColorOrange);
            var vCell   = new PdfPCell(new Phrase(value, valFont))
            {
                BackgroundColor     = ColorWhite,
                Padding             = 8f,
                Border              = Rectangle.NO_BORDER,
                HorizontalAlignment = Element.ALIGN_CENTER
            };
            outer.AddCell(vCell);

            var wrapper = new PdfPCell(outer)
            {
                Padding     = 3f,
                Border      = Rectangle.BOX,
                BorderColor = new BaseColor(0xE5, 0xE7, 0xEB)
            };
            table.AddCell(wrapper);
        }

        private void AddInfoRow(PdfPTable table, string label, string value)
        {
            var labelFont = new Font(Font.FontFamily.HELVETICA, 9f, Font.BOLD, ColorDarkGrey);

            var lblCell = new PdfPCell(new Phrase(label, labelFont))
            {
                BackgroundColor = ColorLightGrey,
                Padding          = 5f
            };
            table.AddCell(lblCell);

            var valCell = new PdfPCell(new Phrase(value ?? "N/A", _bodyFont)) { Padding = 5f };
            table.AddCell(valCell);
        }

        private void AddTableCell(PdfPTable table, string text, BaseColor bg)
        {
            var cell = new PdfPCell(new Phrase(text ?? "", _bodyFont))
            {
                BackgroundColor = bg,
                Padding          = 4f
            };
            table.AddCell(cell);
        }

        private void AddBreakdownRow(PdfPTable table, string category,
            int total, int critical, int high, int medium, int low, BaseColor bg)
        {
            AddTableCell(table, category,           bg);
            AddTableCell(table, total.ToString(),    bg);
            AddTableCell(table, critical.ToString(), bg);
            AddTableCell(table, high.ToString(),     bg);
            AddTableCell(table, medium.ToString(),   bg);
            AddTableCell(table, low.ToString(),      bg);
        }

        private BaseColor GetSeverityColor(Severity severity)
        {
            switch (severity)
            {
                case Severity.Critical: return ColorCritical;
                case Severity.High:     return ColorHigh;
                case Severity.Medium:   return ColorMedium;
                case Severity.Low:      return ColorLow;
                default:                return ColorLightGrey;
            }
        }

        private static string Truncate(string text, int maxLength)
        {
            if (text == null) return null;
            if (text.Length <= maxLength) return text;
            return text.Substring(0, maxLength - 3) + "...";
        }

        private static string FormatDuration(TimeSpan duration)
        {
            if (duration.TotalMinutes >= 1)
                return ((int)duration.TotalMinutes) + " min " + duration.Seconds + " sec";
            return duration.Seconds + " sec";
        }

        private void AddDuplicateCodeSection(Document doc, ScanResult result)
        {
            AddSectionHeader(doc, "DUPLICATE CODE DETECTION");

            if (result.DuplicateBlocks == null || result.DuplicateBlocks.Count == 0)
            {
                var noDupParagraph = new Paragraph("No duplicate code blocks found across the C# files in the solution.", _bodyFont)
                {
                    SpacingBefore = 10f
                };
                doc.Add(noDupParagraph);
                return;
            }

            var introParagraph = new Paragraph($"A total of {result.DuplicateBlocks.Count} duplicate code groups were found. Code duplication can indicate potential maintenance bottlenecks and copy-paste bugs.", _bodyFont)
            {
                SpacingAfter = 15f
            };
            doc.Add(introParagraph);

            int groupIndex = 1;
            foreach (var group in result.DuplicateBlocks)
            {
                var groupTitle = new Paragraph($"Group {groupIndex++}: {group.Similarity} ({group.Locations.Count} occurrences)", _headingFont)
                {
                    SpacingBefore = 15f,
                    SpacingAfter = 5f
                };
                doc.Add(groupTitle);

                var hashText = new Paragraph($"Structural Hash: {group.Hash}", _smallFont)
                {
                    SpacingAfter = 8f
                };
                doc.Add(hashText);

                // Add occurrence locations table
                var locationsTable = new PdfPTable(3);
                locationsTable.WidthPercentage = 100f;
                locationsTable.SetWidths(new float[] { 3f, 5f, 1f });
                locationsTable.SpacingAfter = 10f;
                locationsTable.SplitLate = false;

                // Headers
                locationsTable.AddCell(new PdfPCell(new Phrase("Method", _whiteHeadingFont)) { BackgroundColor = ColorDarkGrey, Padding = 5f });
                locationsTable.AddCell(new PdfPCell(new Phrase("File Path", _whiteHeadingFont)) { BackgroundColor = ColorDarkGrey, Padding = 5f });
                locationsTable.AddCell(new PdfPCell(new Phrase("Line", _whiteHeadingFont)) { BackgroundColor = ColorDarkGrey, Padding = 5f });

                foreach (var loc in group.Locations)
                {
                    locationsTable.AddCell(new PdfPCell(new Phrase(loc.MethodName, _bodyFont)) { Padding = 4f });
                    locationsTable.AddCell(new PdfPCell(new Phrase(loc.FilePath, _bodyFont)) { Padding = 4f });
                    locationsTable.AddCell(new PdfPCell(new Phrase(loc.LineNumber.ToString(), _bodyFont)) { Padding = 4f });
                }

                doc.Add(locationsTable);

                // Add snippet
                var snippetTitle = new Paragraph("Shared Code Snippet Structure:", _smallFont)
                {
                    SpacingAfter = 4f
                };
                doc.Add(snippetTitle);

                var snippetText = group.Snippet ?? "";
                if (snippetText.Length > 1000)
                {
                    snippetText = snippetText.Substring(0, 997) + "...";
                }

                var snippetCell = new PdfPCell(new Phrase(snippetText, _codeFont))
                {
                    BackgroundColor = ColorCodeBg,
                    Padding = 8f
                };
                var snippetTable = new PdfPTable(1) { WidthPercentage = 100f, SpacingAfter = 15f, SplitLate = false };
                snippetTable.AddCell(snippetCell);
                doc.Add(snippetTable);
            }
        }

        /// <summary>
        /// Generates a PDF report summarizing database schema analysis and static review violations.
        /// </summary>
        /// <summary>
        /// Generates a PDF report summarizing database schema analysis and static review violations.
        /// </summary>
        public void GenerateDatabaseReport(ScanSharp.Core.Models.Database.DatabaseModel dbModel, System.Collections.Generic.List<CodeIssue> dbIssues, string outputPath, IProgress<int> progress = null)
        {
            if (dbModel == null) throw new ArgumentNullException(nameof(dbModel));
            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentException("Output path must not be empty.", nameof(outputPath));

            progress?.Report(0);
            InitFonts();

            var document = new Document(PageSize.A4, 30f, 30f, 30f, 30f);

            var realViolations = dbIssues.Where(i => i.RuleId != "SR_ERR" && i.RuleId != "SR_ENC").ToList();
            var notAnalyzed = dbIssues.Where(i => i.RuleId == "SR_ERR" || i.RuleId == "SR_ENC").ToList();

            using (var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
            {
                PdfWriter.GetInstance(document, fs);
                document.Open();

                try
                {
                    // 1. Cover Page
                    AddDatabaseCoverPage(document, dbModel, realViolations, notAnalyzed);
                    progress?.Report(20);

                    // 2. Summary
                    document.NewPage();
                    AddDatabaseSummary(document, dbModel, realViolations, notAnalyzed);
                    progress?.Report(40);

                    // 3. Schema details
                    document.NewPage();
                    AddDatabaseSchemaDetails(document, dbModel);
                    progress?.Report(60);

                    // 4. Detailed Issues
                    document.NewPage();
                    AddDatabaseDetailedIssues(document, realViolations, progress);
                    progress?.Report(80);

                    // 5. Objects Not Analyzed
                    if (notAnalyzed.Count > 0)
                    {
                        document.NewPage();
                        AddDatabaseNotAnalyzedSection(document, notAnalyzed);
                    }
                    progress?.Report(100);
                }
                finally
                {
                    if (document.IsOpen())
                        document.Close();
                }
            }
        }

        private void AddDatabaseCoverPage(Document doc, ScanSharp.Core.Models.Database.DatabaseModel dbModel, System.Collections.Generic.List<CodeIssue> realViolations, System.Collections.Generic.List<CodeIssue> notAnalyzed)
        {
            var spacer = new Paragraph(" ") { SpacingBefore = 60f };
            doc.Add(spacer);

            AddOrangeLine(doc);

            var title = new Paragraph("DATABASE ANALYSIS REPORT\n", _titleFont)
            {
                Alignment = Element.ALIGN_LEFT,
                SpacingBefore = 30f,
                SpacingAfter = 20f
            };
            doc.Add(title);

            var infoTable = new PdfPTable(2)
            {
                WidthPercentage = 70f,
                HorizontalAlignment = Element.ALIGN_LEFT,
                SpacingAfter = 30f
            };
            infoTable.SetWidths(new float[] { 1.5f, 2f });

            AddInfoRow(infoTable, "Server Version", dbModel.ServerVersion ?? "N/A");
            AddInfoRow(infoTable, "Target Database", dbModel.DatabaseName ?? "N/A");
            AddInfoRow(infoTable, "Analysis Date", DateTime.Now.ToString("dd MMMM yyyy"));
            AddInfoRow(infoTable, "Total Violations", realViolations.Count.ToString());
            AddInfoRow(infoTable, "Routines Not Analyzed", notAnalyzed.Count.ToString());
            doc.Add(infoTable);

            AddOrangeLine(doc);

            var footer = new Paragraph("\nCONFIDENTIAL — DATABASE SCHEMA ANALYSIS\n", _smallFont)
            {
                Alignment = Element.ALIGN_CENTER,
                SpacingBefore = 15f
            };
            doc.Add(footer);
        }

        private void AddDatabaseSummary(Document doc, ScanSharp.Core.Models.Database.DatabaseModel dbModel, System.Collections.Generic.List<CodeIssue> realViolations, System.Collections.Generic.List<CodeIssue> notAnalyzed)
        {
            AddSectionHeader(doc, "DATABASE ANALYSIS SUMMARY");

            // Stats Cards
            var statsTable = new PdfPTable(5)
            {
                WidthPercentage = 100f,
                SpacingAfter = 20f
            };
            AddStatCard(statsTable, "Total Tables", dbModel.Tables.Count.ToString());
            AddStatCard(statsTable, "Total FKs", dbModel.ForeignKeys.Count.ToString());
            AddStatCard(statsTable, "Total Routines", dbModel.Objects.Count.ToString());
            AddStatCard(statsTable, "Violations Found", realViolations.Count.ToString());
            AddStatCard(statsTable, "Not Analyzed", notAnalyzed.Count.ToString());
            doc.Add(statsTable);

            int permissionDeniedCount = notAnalyzed.Count(i => i.RuleId == "SR_ERR");
            int encryptedCount = notAnalyzed.Count(i => i.RuleId == "SR_ENC");

            if (notAnalyzed.Count > 0)
            {
                string reasonText = $"Routines Not Analyzed details: {permissionDeniedCount} due to insufficient permissions, {encryptedCount} due to encryption.";
                var reasonPara = new Paragraph(reasonText, _bodyFont)
                {
                    SpacingAfter = 15f
                };
                doc.Add(reasonPara);
            }

            int totalRoutinesCount = dbModel.Objects.Count;
            if (totalRoutinesCount > 0 && ((double)permissionDeniedCount / totalRoutinesCount) >= 0.8)
            {
                var warningBorder = new PdfPTable(1) { WidthPercentage = 100f, SpacingAfter = 15f };
                var warningCell = new PdfPCell(new Phrase($"WARNING: {permissionDeniedCount} of {totalRoutinesCount} routines could not be analyzed due to insufficient VIEW DEFINITION permissions. Grant this permission to the connecting login and re-scan for a complete analysis.", new Font(Font.FontFamily.HELVETICA, 10f, Font.BOLD, ColorCritical)))
                {
                    BackgroundColor = new BaseColor(254, 242, 242), // Light red background
                    BorderColor = ColorCritical,
                    BorderWidth = 1f,
                    Padding = 12f
                };
                warningBorder.AddCell(warningCell);
                doc.Add(warningBorder);
            }

            // Category breakdown
            AddSectionSubHeader(doc, "Violations Breakdown by Severity");

            var table = new PdfPTable(2)
            {
                WidthPercentage = 50f,
                HorizontalAlignment = Element.ALIGN_LEFT,
                SpacingAfter = 15f
            };
            table.SetWidths(new float[] { 2f, 1f });

            foreach (var h in new[] { "Severity", "Count" })
            {
                var cell = new PdfPCell(new Phrase(h, _whiteHeadingFont)) { BackgroundColor = ColorDarkGrey, Padding = 6f };
                table.AddCell(cell);
            }

            var severities = new[] { Severity.Critical, Severity.High, Severity.Medium, Severity.Low, Severity.Info };
            foreach (var sev in severities)
            {
                int count = realViolations.Count(i => i.Severity == sev);
                table.AddCell(new PdfPCell(new Phrase(sev.ToString(), _bodyFont)) { Padding = 5f });
                table.AddCell(new PdfPCell(new Phrase(count.ToString(), _bodyFont)) { Padding = 5f, HorizontalAlignment = Element.ALIGN_CENTER });
            }
            doc.Add(table);
        }

        private void AddDatabaseNotAnalyzedSection(Document doc, System.Collections.Generic.List<CodeIssue> notAnalyzed)
        {
            AddSectionHeader(doc, "OBJECTS NOT ANALYZED");

            if (notAnalyzed.Count == 0)
            {
                doc.Add(new Paragraph("All database routines were successfully analyzed.", _bodyFont));
                return;
            }

            var table = new PdfPTable(3)
            {
                WidthPercentage = 100f,
                SpacingAfter = 15f,
                SplitLate = false
            };
            table.SetWidths(new float[] { 3f, 1.5f, 4f });

            foreach (var h in new[] { "Routine Name", "Status", "Detailed Reason" })
            {
                var cell = new PdfPCell(new Phrase(h, _whiteHeadingFont)) { BackgroundColor = ColorDarkGrey, Padding = 6f };
                table.AddCell(cell);
            }

            bool alt = false;
            foreach (var issue in notAnalyzed.OrderBy(i => i.FileName))
            {
                var bg = alt ? ColorLightGrey : ColorWhite;
                string status = issue.RuleId == "SR_ENC" ? "Encrypted" : "Permission Denied";

                table.AddCell(new PdfPCell(new Phrase(issue.FileName, _bodyFont)) { BackgroundColor = bg, Padding = 5f });
                table.AddCell(new PdfPCell(new Phrase(status, _bodyFont)) { BackgroundColor = bg, Padding = 5f });
                table.AddCell(new PdfPCell(new Phrase(issue.Description, _bodyFont)) { BackgroundColor = bg, Padding = 5f });
                alt = !alt;
            }

            doc.Add(table);
        }

        private void AddDatabaseSchemaDetails(Document doc, ScanSharp.Core.Models.Database.DatabaseModel dbModel)
        {
            AddSectionHeader(doc, "DATABASE SCHEMA DETAILS");

            // Tables summary
            AddSectionSubHeader(doc, "Schema Tables");
            var tableGrid = new PdfPTable(4)
            {
                WidthPercentage = 100f,
                SpacingAfter = 20f,
                SplitLate = false
            };
            tableGrid.SetWidths(new float[] { 3f, 1f, 1f, 1f });

            foreach (var h in new[] { "Table Name", "Columns Count", "PK Columns", "Indexed Columns" })
            {
                var cell = new PdfPCell(new Phrase(h, _whiteHeadingFont)) { BackgroundColor = ColorDarkGrey, Padding = 6f };
                tableGrid.AddCell(cell);
            }

            foreach (var t in dbModel.Tables)
            {
                tableGrid.AddCell(new PdfPCell(new Phrase(t.FullName, _bodyFont)) { Padding = 5f });
                tableGrid.AddCell(new PdfPCell(new Phrase(t.Columns.Count.ToString(), _bodyFont)) { Padding = 5f, HorizontalAlignment = Element.ALIGN_CENTER });
                tableGrid.AddCell(new PdfPCell(new Phrase(t.Columns.Count(c => c.IsPrimaryKey).ToString(), _bodyFont)) { Padding = 5f, HorizontalAlignment = Element.ALIGN_CENTER });
                tableGrid.AddCell(new PdfPCell(new Phrase(t.IndexedColumns.Count.ToString(), _bodyFont)) { Padding = 5f, HorizontalAlignment = Element.ALIGN_CENTER });
            }
            doc.Add(tableGrid);

            // Routines summary
            AddSectionSubHeader(doc, "Stored Procedures & Functions");
            var routineGrid = new PdfPTable(4)
            {
                WidthPercentage = 100f,
                SpacingAfter = 15f,
                SplitLate = false
            };
            routineGrid.SetWidths(new float[] { 3f, 1.2f, 1.2f, 2f });

            foreach (var h in new[] { "Routine Name", "Type", "Encryption", "Status" })
            {
                var cell = new PdfPCell(new Phrase(h, _whiteHeadingFont)) { BackgroundColor = ColorDarkGrey, Padding = 6f };
                routineGrid.AddCell(cell);
            }

            foreach (var r in dbModel.Objects)
            {
                routineGrid.AddCell(new PdfPCell(new Phrase(r.FullName, _bodyFont)) { Padding = 5f });
                routineGrid.AddCell(new PdfPCell(new Phrase(r.ObjectType, _bodyFont)) { Padding = 5f, HorizontalAlignment = Element.ALIGN_CENTER });
                routineGrid.AddCell(new PdfPCell(new Phrase(r.IsEncrypted ? "Yes" : "No", _bodyFont)) { Padding = 5f, HorizontalAlignment = Element.ALIGN_CENTER });

                string status = "Analyzed";
                if (r.IsEncrypted) status = "Source unavailable: object is encrypted";
                routineGrid.AddCell(new PdfPCell(new Phrase(status, _bodyFont)) { Padding = 5f });
            }
            doc.Add(routineGrid);
        }

        private void AddDatabaseDetailedIssues(Document doc, System.Collections.Generic.List<CodeIssue> dbIssues, IProgress<int> progress)
        {
            AddSectionHeader(doc, "DETAILED DATABASE VIOLATIONS");

            if (dbIssues.Count == 0)
            {
                doc.Add(new Paragraph("No static analysis violations found in the database routines.", _bodyFont));
                return;
            }

            int total = dbIssues.Count;
            int renderLimit = 5000;
            int countToRender = Math.Min(total, renderLimit);

            if (total > renderLimit)
            {
                var warningPara = new Paragraph(
                    $"NOTICE: The scan found {total} database issues. The detailed database violations section is capped at the first {renderLimit} most severe issues to preserve document readability and stability. All {total} issues are accessible in the ScanSharp interactive user interface.",
                    new Font(Font.FontFamily.HELVETICA, 10f, Font.ITALIC, ColorOrange))
                {
                    SpacingAfter = 15f
                };
                doc.Add(warningPara);
            }

            for (int index = 0; index < countToRender; index++)
            {
                var issue = dbIssues[index];

                var headerTable = new PdfPTable(2)
                {
                    WidthPercentage = 100f,
                    SpacingBefore = 10f,
                    SpacingAfter = 4f,
                    SplitLate = false
                };
                headerTable.SetWidths(new float[] { 4f, 1f });

                var leftCell = new PdfPCell(new Phrase($"{issue.RuleId}: {issue.FileName}", _headingFont))
                {
                    Border = Rectangle.NO_BORDER,
                    VerticalAlignment = Element.ALIGN_MIDDLE
                };
                headerTable.AddCell(leftCell);

                var sevColor = ColorLow;
                if (issue.Severity == Severity.Critical) sevColor = ColorCritical;
                else if (issue.Severity == Severity.High) sevColor = ColorHigh;
                else if (issue.Severity == Severity.Medium) sevColor = ColorMedium;

                var rightCell = new PdfPCell(new Phrase(issue.Severity.ToString().ToUpper(), _whiteHeadingFont))
                {
                    BackgroundColor = sevColor,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    Padding = 4f
                };
                headerTable.AddCell(rightCell);
                doc.Add(headerTable);

                var detailsTable = new PdfPTable(2)
                {
                    WidthPercentage = 100f,
                    SpacingAfter = 10f,
                    SplitLate = false
                };
                detailsTable.SetWidths(new float[] { 1.5f, 4f });

                AddInfoRow(detailsTable, "Category", issue.IssueType);
                AddInfoRow(detailsTable, "Description", issue.Description);
                AddInfoRow(detailsTable, "Line Number", issue.LineNumber.ToString());
                AddInfoRow(detailsTable, "Recommendation", issue.Recommendation);
                AddInfoRow(detailsTable, "Suggested Fix", issue.SuggestedFix);
                doc.Add(detailsTable);

                if (issue.CodeSnippet != null && issue.CodeSnippet.Length > 0)
                {
                    AddCodeSnippet(doc, issue);
                }

                doc.Add(new Paragraph(" "));
            }
        }
    }
}
