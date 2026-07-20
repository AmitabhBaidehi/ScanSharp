using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace ScanSharp.Core.SqlRules
{
    /// <summary>
    /// Abstract base class that all SQL static analysis rules inherit from.
    /// Provides shared helpers for building <see cref="CodeIssue"/> objects
    /// and extracting code snippets around the issue lines.
    /// </summary>
    public abstract class SqlReviewRuleBase : ISqlReviewRule
    {
        /// <inheritdoc/>
        public abstract string RuleId { get; }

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
        public abstract List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null);

        /// <summary>
        /// Default recommendation text for this rule.
        /// </summary>
        protected virtual string Recommendation => Description;

        /// <summary>
        /// Builds a <see cref="CodeIssue"/> with common fields populated and snippet extracted around line number.
        /// </summary>
        protected CodeIssue CreateIssue(
            string sourceText,
            string objectName,
            int lineNumber,
            string description = null,
            string recommendation = null,
            Severity? severity = null)
        {
            var lines = string.IsNullOrEmpty(sourceText) 
                ? new string[0] 
                : sourceText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

            var (snippet, highlightIndex) = ExtractSnippet(lines, lineNumber);

            return new CodeIssue
            {
                RuleId               = RuleId,
                FileName             = objectName,
                FilePath             = objectName,
                ProjectName          = "Database",
                MethodName           = string.Empty,
                LineNumber           = lineNumber,
                IssueType            = Category,
                Severity             = severity ?? Severity,
                Description          = description ?? Description,
                Recommendation       = recommendation ?? Recommendation,
                SuggestedFix         = !string.IsNullOrEmpty(SuggestedFix) ? SuggestedFix : "Fix: Refer to SQL guidelines.",
                CodeSnippet          = snippet,
                SnippetHighlightLine = highlightIndex
            };
        }

        private static (string[] Snippet, int HighlightIndex) ExtractSnippet(string[] lines, int lineNumber)
        {
            if (lines == null || lines.Length == 0) return (new string[0], -1);

            int targetIndex = lineNumber - 1;
            if (targetIndex < 0 || targetIndex >= lines.Length) return (new string[0], -1);

            int start = Math.Max(0, targetIndex - 5);
            int end = Math.Min(lines.Length - 1, targetIndex + 5);

            var snippetLines = new List<string>();
            int highlightIndex = -1;

            for (int i = start; i <= end; i++)
            {
                bool isHighlight = i == targetIndex;
                if (isHighlight) highlightIndex = snippetLines.Count;

                string lineNum = (i + 1).ToString().PadLeft(4);
                string prefix = isHighlight ? ">>>" : "   ";
                snippetLines.Add($"{lineNum}{prefix}  {lines[i]}");
            }

            return (snippetLines.ToArray(), highlightIndex);
        }
    }
}
