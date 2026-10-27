using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM042 — Legacy Core Stylesheet (corev15.css / corev4.css) Dependency Review.
    /// Detection: [CONTEXT-AWARE] — Identifies explicit dependencies on legacy SharePoint core stylesheets.
    /// Emphasizes selector audit and responsive compatibility review rather than suggesting non-existent corev16.css.
    /// </summary>
    public class SPM042CoreCssRule : CodeReviewRuleBase
    {
        private static readonly Regex CoreCssRegex = new Regex(
            @"(?i)\bcorev(?:15|4)\.css\b",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <inheritdoc/>
        public override string RuleId => "SPM042";

        /// <inheritdoc/>
        public override string Title => "Legacy Core Stylesheet (corev15.css/corev4.css) Dependency Review";

        /// <inheritdoc/>
        public override string Description => "Legacy Core Stylesheet (corev15.css/corev4.css) Dependency Review.";

        /// <inheritdoc/>
        public override string Category => "Branding";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Audit custom branding and CSS rules that depend on SharePoint 2016 core stylesheet classes (corev15.css). Verify styling compatibility against SharePoint SE modern layout structures.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType)
        {
            return fileType == FileTypeTokens.Aspx ||
                   fileType == FileTypeTokens.Css ||
                   fileType == "html" ||
                   fileType == "htm" ||
                   fileType == FileTypeTokens.CSharp;
        }

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            var matches = CoreCssRegex.Matches(context.RawContent);
            foreach (Match match in matches)
            {
                if (CodeContextClassifier.IsComment(context, match.Index))
                    continue;

                int lineNumber = GetLineNumber(context.RawContent, match.Index);
                if (CodeContextClassifier.IsCommentOnlyLine(context, lineNumber))
                    continue;

                var issue = CreateIssue(context, lineNumber, "",
                    description: $"File references legacy stylesheet '{match.Value}'. Custom CSS overrides targeting legacy core classes may cause rendering differences in SharePoint SE.",
                    recommendation: Recommendation,
                    severity: Severity.Low);

                issue.Title = Title;
                issue.Confidence = "Review";
                issue.DetectionType = "Context-Aware";
                issue.MigrationImpact = "Low/Advisory. SharePoint SE modern UI uses updated Fluent typography and CSS variables; legacy core classes may not apply to modern page layouts.";
                issue.SuggestedFix = "// Audit custom CSS rules and update selectors to target SharePoint SE modern layout containers.";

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
