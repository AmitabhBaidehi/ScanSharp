using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Extracts exact, uninvented source code context from scanned files on disk,
    /// formats multi-line code windows with line numbers, and highlights offending expressions.
    /// Phase 3.1: Returns explicit unavailable reasons on failure; uses verbatim detected
    /// expression for highlighting; DeriveContextScope never returns blank.
    /// </summary>
    public static class SourceContextExtractor
    {
        private static readonly Regex RegexXmlControl = new Regex(@"<([a-zA-Z0-9_:]+)[^>]*>", RegexOptions.Compiled);
        private static readonly Regex RegexScriptTag = new Regex(@"<script[^>]*src=['""]([^'""]+)['""]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexJsFunction = new Regex(@"function\s+([a-zA-Z_$][a-zA-Z0-9_$]*)\s*\(", RegexOptions.Compiled);
        private static readonly Regex RegexXmlElement = new Regex(@"</?([a-zA-Z0-9_:]+)", RegexOptions.Compiled);
        private static readonly Regex RegexConfigKey = new Regex(@"key=['""]([^'""]+)['""]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexAspxDirective = new Regex(@"<%@\s+(\w+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Retrieves a formatted code window (5 lines before, finding line with marker, 5 lines after)
        /// from the physical file on disk. Convenience overload.
        /// </summary>
        public static string[] ExtractSourceWindow(string filePath, int lineNumber, string rawSnippet, out string detectedExpression)
        {
            return ExtractSourceWindow(filePath, lineNumber, rawSnippet, out detectedExpression, out _);
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string[]> FileLinesCache =
            new System.Collections.Concurrent.ConcurrentDictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        private static string[] GetFileLines(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return null;

            return FileLinesCache.GetOrAdd(filePath, path =>
            {
                try { return File.ReadAllLines(path); }
                catch { return new string[0]; }
            });
        }

        /// <summary>
        /// Phase 3.1 R1: Retrieves a formatted code window (5 lines before, finding line(s), 5 lines after)
        /// from the physical file on disk.
        /// If extraction fails, sets <paramref name="unavailableReason"/> and returns a single-element array.
        /// Never generates or infers fake snippet content.
        /// </summary>
        /// <param name="filePath">Absolute file path</param>
        /// <param name="lineNumber">1-based line number</param>
        /// <param name="rawSnippet">Fallback snippet from CodeIssue.CodeSnippet</param>
        /// <param name="detectedExpression">Out: the exact detected expression for highlighting</param>
        /// <param name="unavailableReason">Out: reason string if extraction failed, null on success</param>
        /// <param name="issueDetectedExpression">Optional: the expression detected by the rule engine (from EvidenceNotes or DetectedExpression field)</param>
        /// <returns>Formatted source window lines, or a single-element array with unavailable reason</returns>
        public static string[] ExtractSourceWindow(string filePath, int lineNumber, string rawSnippet,
            out string detectedExpression, out string unavailableReason, string issueDetectedExpression = null)
        {
            detectedExpression = string.Empty;
            unavailableReason = null;

            // Phase 3.1 R1: Try disk extraction first with explicit failure reasons
            if (!string.IsNullOrWhiteSpace(filePath))
            {
                if (!File.Exists(filePath))
                {
                    unavailableReason = $"Source unavailable: File not found at '{Path.GetFileName(filePath)}'";
                }
                else
                {
                    try
                    {
                        var allLines = GetFileLines(filePath);
                        if (allLines == null || allLines.Length == 0)
                        {
                            unavailableReason = $"Source unavailable: File '{Path.GetFileName(filePath)}' is empty";
                        }
                        else if (lineNumber < 1)
                        {
                            unavailableReason = $"Source unavailable: Invalid line number ({lineNumber}) for '{Path.GetFileName(filePath)}'";
                        }
                        else
                        {
                            int zeroBased = Math.Min(allLines.Length - 1, Math.Max(0, lineNumber - 1));
                            int start = Math.Max(0, zeroBased - 5);
                            int end = Math.Min(allLines.Length - 1, zeroBased + 5);

                            var result = new List<string>();
                            string findingLineText = allLines[zeroBased];

                            // Phase 3.1 R2: Use issueDetectedExpression verbatim first, then heuristic
                            detectedExpression = ResolveDetectedExpression(findingLineText, issueDetectedExpression);

                            for (int i = start; i <= end; i++)
                            {
                                int currentLineNum = i + 1;
                                string lineText = allLines[i];

                                if (i == zeroBased)
                                {
                                    result.Add($"{currentLineNum,5} | >>> {lineText} <<<");
                                }
                                else
                                {
                                    result.Add($"{currentLineNum,5} |     {lineText}");
                                }
                            }
                            return result.ToArray();
                        }
                    }
                    catch (UnauthorizedAccessException)
                    {
                        unavailableReason = $"Source unavailable: Access denied reading '{Path.GetFileName(filePath)}'";
                    }
                    catch (IOException ex)
                    {
                        unavailableReason = $"Source unavailable: I/O error reading '{Path.GetFileName(filePath)}' — {ex.Message}";
                    }
                    catch (Exception ex)
                    {
                        unavailableReason = $"Source unavailable: Unexpected error reading '{Path.GetFileName(filePath)}' — {ex.GetType().Name}";
                    }
                }
            }
            else
            {
                unavailableReason = "Source unavailable: No file path recorded for this finding";
            }

            // Fallback: Parse existing rawSnippet from CodeIssue
            if (!string.IsNullOrWhiteSpace(rawSnippet))
            {
                var lines = rawSnippet.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                var formatted = new List<string>();
                int currentLine = Math.Max(1, lineNumber - 2);

                foreach (var line in lines)
                {
                    if (line.Contains(">>>") || (!string.IsNullOrEmpty(detectedExpression) && line.IndexOf(detectedExpression, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        formatted.Add($"{currentLine,5} | >>> {line.Replace(">>>", "").Trim()} <<<");
                    }
                    else
                    {
                        formatted.Add($"{currentLine,5} |     {line}");
                    }
                    currentLine++;
                }

                // If we have a raw snippet, clear the unavailable reason since we do have something
                unavailableReason = null;
                if (string.IsNullOrWhiteSpace(detectedExpression))
                {
                    detectedExpression = ExtractOffendingToken(string.Join("\n", lines));
                }
                return formatted.ToArray();
            }

            // No source available at all — return the reason as a source window entry
            return new[] { unavailableReason ?? "Source unavailable: No source data available" };
        }


        /// <summary>
        /// Resolves the detected expression to highlight in the source window.
        /// Phase 3.1 R2: Prefers the verbatim expression from the rule engine over heuristic.
        /// </summary>
        private static string ResolveDetectedExpression(string lineText, string issueDetectedExpression)
        {
            // First: use the exact expression from the rule engine if it appears verbatim in the line
            if (!string.IsNullOrWhiteSpace(issueDetectedExpression))
            {
                string cleaned = issueDetectedExpression.Trim();
                if (lineText.IndexOf(cleaned, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return cleaned;
                }
                // Try partial match (e.g. evidence "topicName variable in CAML" → extract "topicName")
                var words = cleaned.Split(new[] { ' ', ',', ';', ':', '(', ')', '[', ']' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var word in words)
                {
                    if (word.Length > 3 && lineText.IndexOf(word, StringComparison.Ordinal) >= 0)
                    {
                        return word;
                    }
                }
            }

            // Fallback: heuristic extraction from line content
            return ExtractOffendingToken(lineText);
        }

        /// <summary>
        /// Derives a meaningful structural context name when standard C# MethodName is empty.
        /// Phase 3.1 R3: Never returns empty string or bare "()" — always provides structural context.
        /// </summary>
        public static string DeriveContextScope(string filePath, string rawLine, string className, string methodName)
        {
            // Phase 3.1 R3: If we have both class and method, return Class.Method()
            if (!string.IsNullOrWhiteSpace(methodName) && methodName != "()")
            {
                string cleanMethod = methodName.TrimEnd('(', ')');
                if (string.IsNullOrWhiteSpace(cleanMethod))
                {
                    // Method was just "()" — fall through to other context
                }
                else
                {
                    return !string.IsNullOrWhiteSpace(className)
                        ? $"{className}.{cleanMethod}()"
                        : $"{cleanMethod}()";
                }
            }

            if (!string.IsNullOrWhiteSpace(className))
            {
                return $"{className} [Class Scope]";
            }

            string ext = Path.GetExtension(filePath ?? "").ToLowerInvariant();

            // Phase 3.1 R3: Inspect raw line content for structural context
            if (!string.IsNullOrWhiteSpace(rawLine))
            {
                // ASPX: check for control, directive, script tag
                var scriptMatch = RegexScriptTag.Match(rawLine);
                if (scriptMatch.Success)
                {
                    return $"<script src=\"{Path.GetFileName(scriptMatch.Groups[1].Value)}\">";
                }

                var directiveMatch = RegexAspxDirective.Match(rawLine);
                if (directiveMatch.Success)
                {
                    return $"<%@ {directiveMatch.Groups[1].Value} %> [Page Directive]";
                }

                // JS: check for function declaration
                var jsFuncMatch = RegexJsFunction.Match(rawLine);
                if (jsFuncMatch.Success)
                {
                    return $"{jsFuncMatch.Groups[1].Value}() [JS Function]";
                }

                // XML/Config: check for element path
                if (ext == ".config" || ext == ".xml")
                {
                    var configKeyMatch = RegexConfigKey.Match(rawLine);
                    if (configKeyMatch.Success)
                    {
                        return $"<appSettings key=\"{configKeyMatch.Groups[1].Value}\">";
                    }
                    var xmlElemMatch = RegexXmlElement.Match(rawLine);
                    if (xmlElemMatch.Success)
                    {
                        return $"<{xmlElemMatch.Groups[1].Value}> [Config Element]";
                    }
                }

                var xmlControlMatch = RegexXmlControl.Match(rawLine);
                if (xmlControlMatch.Success)
                {
                    return $"<{xmlControlMatch.Groups[1].Value}> [Markup Element]";
                }

                if (rawLine.IndexOf("Session", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "[Session State Access]";
                }

                if (rawLine.IndexOf("class ", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "[Class Declaration]";
                }
            }

            // Phase 3.1 R3: File-type-based fallback — never empty
            switch (ext)
            {
                case ".config":
                    return "<configuration> [Config Section]";
                case ".aspx":
                case ".ascx":
                case ".master":
                    return "<asp:Page> [Markup Layout]";
                case ".js":
                    return "[Top-Level Script Execution]";
                case ".css":
                    return "[Stylesheet Scope]";
                case ".xml":
                    return "[XML Document Scope]";
                case ".cs":
                    return "[C# Module Scope]";
                default:
                    return "[File Scope]";
            }
        }

        private static string ExtractOffendingToken(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return string.Empty;

            if (line.IndexOf("SPContext.Current", StringComparison.OrdinalIgnoreCase) >= 0) return "SPContext.Current";
            if (line.IndexOf("RunWithElevatedPrivileges", StringComparison.OrdinalIgnoreCase) >= 0) return "SPSecurity.RunWithElevatedPrivileges";
            if (line.IndexOf("new SPSite", StringComparison.OrdinalIgnoreCase) >= 0) return "new SPSite(...)";
            if (line.IndexOf(".OpenWeb(", StringComparison.OrdinalIgnoreCase) >= 0) return ".OpenWeb(...)";
            if (line.IndexOf("HttpContext.Current.Session", StringComparison.OrdinalIgnoreCase) >= 0) return "HttpContext.Current.Session";
            if (line.IndexOf("Session[", StringComparison.OrdinalIgnoreCase) >= 0) return "Session[...]";
            if (line.IndexOf("/_layouts/15/", StringComparison.OrdinalIgnoreCase) >= 0) return "/_layouts/15/";
            if (line.IndexOf("XmlDocument", StringComparison.OrdinalIgnoreCase) >= 0) return "XmlDocument";
            if (line.IndexOf(".Query", StringComparison.OrdinalIgnoreCase) >= 0) return ".Query";
            if (line.IndexOf("SPQuery", StringComparison.OrdinalIgnoreCase) >= 0) return "SPQuery";
            if (line.IndexOf("ExecuteQuery", StringComparison.OrdinalIgnoreCase) >= 0) return "ExecuteQuery()";
            if (line.IndexOf("table2excel", StringComparison.OrdinalIgnoreCase) >= 0) return "table2excel";
            if (line.IndexOf("jszip", StringComparison.OrdinalIgnoreCase) >= 0) return "jszip";
            if (line.IndexOf("FileSaver", StringComparison.OrdinalIgnoreCase) >= 0) return "FileSaver";
            if (line.IndexOf("excellentexport", StringComparison.OrdinalIgnoreCase) >= 0) return "excellentexport";
            if (line.IndexOf("jquery-", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Try to extract the actual version reference
                int idx = line.IndexOf("jquery-", StringComparison.OrdinalIgnoreCase);
                int end = idx + 7; // past "jquery-"
                while (end < line.Length && (char.IsDigit(line[end]) || line[end] == '.'))
                    end++;
                if (end > idx + 7)
                    return line.Substring(idx, end - idx);
                return "jquery-1.x";
            }
            if (line.IndexOf("DataTables", StringComparison.OrdinalIgnoreCase) >= 0) return "DataTables";
            if (line.IndexOf("buttons.html5", StringComparison.OrdinalIgnoreCase) >= 0) return "buttons.html5";
            if (line.IndexOf("jquery.validate", StringComparison.OrdinalIgnoreCase) >= 0) return "jquery.validate";
            if (line.IndexOf("jquery-ui", StringComparison.OrdinalIgnoreCase) >= 0) return "jquery-ui";
            if (line.IndexOf("moment", StringComparison.OrdinalIgnoreCase) >= 0) return "moment.js";
            if (line.IndexOf("SP.UI.ModalDialog", StringComparison.OrdinalIgnoreCase) >= 0) return "SP.UI.ModalDialog";
            if (line.IndexOf("SP.SOD", StringComparison.OrdinalIgnoreCase) >= 0) return "SP.SOD";

            return line.Trim();
        }
    }
}
