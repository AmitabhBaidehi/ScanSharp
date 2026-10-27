using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.IO;

namespace ScanSharp.Core.Rules
{
    /// <summary>
    /// Abstract base class that all 60 code review rules should inherit from.
    /// Provides shared helpers for building <see cref="CodeIssue"/> objects
    /// and extracting 11-line code snippets, so individual rules stay focused
    /// on detection logic only.
    /// </summary>
    public abstract class CodeReviewRuleBase : ICodeReviewRule
    {
        /// <inheritdoc/>
        public abstract string RuleId { get; }
 
        /// <inheritdoc/>
        public virtual string Title => Description;

        /// <inheritdoc/>
        public abstract string Description { get; }
 
        /// <inheritdoc/>
        public abstract string Category { get; }
 
        /// <inheritdoc/>
        public abstract Severity Severity { get; }

        /// <inheritdoc/>
        public bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public string SuggestedFix { get; set; } = string.Empty;

        /// <inheritdoc/>
        public abstract List<CodeIssue> Analyze(FileContext context);

        /// <inheritdoc/>
        public abstract bool AppliesTo(string fileType);

        // ─────────────────────────────────────────────────────────────────────────
        // Shared helpers
        // ─────────────────────────────────────────────────────────────────────────

        /// <summary>Gets the verified official Microsoft documentation reference title.</summary>
        public virtual string OfficialReference => string.Empty;

        /// <summary>Gets the URL to official Microsoft documentation for this rule.</summary>
        public virtual string OfficialReferenceUrl => string.Empty;

        /// <summary>Gets the platform status for this rule.</summary>
        public virtual string PlatformStatus => "Supported";

        /// <summary>Gets the operational impact category for this rule.</summary>
        public virtual string OperationalImpact => "Modernization";

        /// <summary>
        /// Gets the default recommendation text for this rule.
        /// Override in subclasses to provide rule-specific wording.
        /// Falls back to the Description when not overridden.
        /// </summary>
        protected virtual string Recommendation => Description;

        /// <summary>
        /// Builds a <see cref="CodeIssue"/> with all common fields populated
        /// and the code snippet extracted around <paramref name="lineNumber"/>.
        /// </summary>
        /// <param name="context">The file context being analyzed.</param>
        /// <param name="lineNumber">1-based line number of the detected issue.</param>
        /// <param name="methodName">Enclosing method name, or empty string.</param>
        /// <param name="description">Optional description override; uses rule Description if null.</param>
        /// <param name="recommendation">Optional recommendation override.</param>
        /// <param name="severity">Optional severity override; uses rule Severity if null.</param>
        /// <returns>A fully populated CodeIssue.</returns>
        protected CodeIssue CreateIssue(
            FileContext context,
            int lineNumber,
            string methodName = "",
            string description = null,
            string recommendation = null,
            Severity? severity = null)
        {
            var (snippet, highlightIndex) = ExtractSnippet(context.Lines, lineNumber);

            return new CodeIssue
            {
                RuleId              = RuleId,
                Title               = Title,
                FileName            = context.FileName,
                FilePath            = context.FilePath,
                ProjectName         = context.ProjectName,
                MethodName          = methodName,
                LineNumber          = lineNumber,
                IssueType           = Category,
                Severity            = severity ?? Severity,
                Description         = description ?? Description,
                Recommendation      = recommendation ?? Recommendation,
                SuggestedFix        = !string.IsNullOrEmpty(SuggestedFix) ? SuggestedFix : "Fix: Refer to rule guidelines.",
                OfficialReference   = OfficialReference,
                OfficialReferenceUrl = OfficialReferenceUrl,
                PlatformStatus      = PlatformStatus,
                OperationalImpact   = OperationalImpact,
                CodeSnippet         = snippet,
                SnippetHighlightLine = highlightIndex
            };
        }

        /// <summary>
        /// Extracts a snippet of up to 11 lines centred on <paramref name="lineNumber"/>
        /// (5 before, the issue line, 5 after). Each line is prefixed with its
        /// 1-based line number and the issue line is prefixed with ">>>".
        /// </summary>
        /// <param name="lines">All lines of the file (0-based array).</param>
        /// <param name="lineNumber">1-based line number of the issue.</param>
        /// <returns>
        /// A tuple of (snippetLines, highlightIndex) where highlightIndex is the
        /// 0-based index into snippetLines that corresponds to the issue line.
        /// </returns>
        protected static (string[] Snippet, int HighlightIndex) ExtractSnippet(
            string[] lines,
            int lineNumber)
        {
            if (lines is null || lines.Length == 0)
                return (Array.Empty<string>(), 0);

            // Convert to 0-based
            int zeroBasedLine = Math.Max(0, lineNumber - 1);
            int start         = Math.Max(0, zeroBasedLine - 5);
            int end           = Math.Min(lines.Length - 1, zeroBasedLine + 5);

            var snippetLines    = new List<string>();
            int highlightIndex  = 0;

            for (int i = start; i <= end; i++)
            {
                bool isHighlight = i == zeroBasedLine;
                if (isHighlight) highlightIndex = snippetLines.Count;

                var lineNum    = (i + 1).ToString().PadLeft(4);
                var prefix     = isHighlight ? ">>>" : "   ";
                snippetLines.Add($"{lineNum}{prefix}  {lines[i]}");
            }

            return (snippetLines.ToArray(), highlightIndex);
        }

        /// <summary>
        /// Determines whether a file is a code-behind file based on its name
        /// (e.g. Default.aspx.cs, UserControl.ascx.cs).
        /// </summary>
        /// <param name="fileName">The file name to check.</param>
        /// <returns>True if the file is a WebForms code-behind file.</returns>
        protected static bool IsCodeBehindFile(string fileName)
        {
            return fileName.EndsWith(".aspx.cs",   StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".ascx.cs",   StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".master.cs",  StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Checks whether the file's content references Microsoft.SharePoint,
        /// which identifies it as a SharePoint-context file.
        /// </summary>
        /// <param name="context">The file context to inspect.</param>
        /// <returns>True if the file imports or references SharePoint APIs.</returns>
        protected static bool IsSharePointFile(FileContext context)
        {
            return context.RawContent.IndexOf("Microsoft.SharePoint",
                StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
