using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM063 — Legacy HTTP Module ASP.NET Session State Dependency.
    /// Detection: [CONTEXT-AWARE / ROSLYN-AST] — Identifies active HttpContext.Current.Session usage in executable code.
    /// Fully ignores commented-out code, XML comments, and string literals.
    /// </summary>
    public class SPM063SessionStateRule : CodeReviewRuleBase
    {
        private static readonly Regex SessionStateRegex = new Regex(
            @"(?i)\bHttpContext\.Current\.Session(?:\s*\[|\.)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <inheritdoc/>
        public override string RuleId => "SPM063";

        /// <inheritdoc/>
        public override string Title => "Legacy HTTP Module ASP.NET Session State Dependency";

        /// <inheritdoc/>
        public override string Description => "Legacy HTTP Module ASP.NET Session State Dependency.";

        /// <inheritdoc/>
        public override string Category => "Architecture";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        protected override string Recommendation =>
            "ASP.NET in-proc Session State is unreliable in load-balanced SharePoint SE farms. Replace Session state with Distributed Cache, Redis, or stateless claims/tokens.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType)
        {
            return fileType == FileTypeTokens.CSharp ||
                   fileType == FileTypeTokens.Aspx;
        }

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            var matches = SessionStateRegex.Matches(context.RawContent);
            foreach (Match match in matches)
            {
                // Strict check: Ignore all comments and string literals
                if (CodeContextClassifier.IsComment(context, match.Index) ||
                    CodeContextClassifier.IsStringLiteral(context, match.Index))
                {
                    continue;
                }

                int lineNumber = GetLineNumber(context.RawContent, match.Index);
                if (CodeContextClassifier.IsCommentOnlyLine(context, lineNumber))
                {
                    continue;
                }

                var issue = CreateIssue(context, lineNumber, "",
                    description: "Executable code accesses ASP.NET SessionState via 'HttpContext.Current.Session'. In-proc session fails across load-balanced SharePoint SE web front-ends.",
                    recommendation: Recommendation,
                    severity: Severity.High);

                issue.Title = "ASP.NET Session State Dependency";
                issue.Confidence = "Confirmed";
                issue.DetectionType = "Context-Aware";
                issue.MigrationImpact = "High risk. Farm users will experience dropped session data and state corruption when requests are load-balanced across multiple SharePoint SE web front ends.";
                issue.SuggestedFix = "// Replace HttpContext.Current.Session with Redis Cache, Distributed Cache, or ClaimsPrincipal tokens.";

                int lastNewline = context.RawContent.LastIndexOf('\n', Math.Max(0, match.Index - 1));
                issue.ColumnNumber = lastNewline >= 0 ? (match.Index - lastNewline) : (match.Index + 1);

                issues.Add(issue);
            }

            return issues;
        }

        private static int GetLineNumber(string content, int index)
        {
            int line = 1;
            for (int i = 0; i < index && i < content.Length; i++)
            {
                if (content[i] == '\n') line++;
            }
            return line;
        }
    }
}
