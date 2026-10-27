using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM053 — Hardcoded /_layouts/15/ Layout Path Review.
    /// Detection: [CONTEXT-AWARE] — Evaluates /_layouts/15/ path usages. Distinguishes unsafe dynamic
    /// path concatenation and host-bound absolute URLs from valid SharePoint virtual layout URLs.
    /// For ambiguous standard references, produces an advisory 'Review' finding rather than an absolute violation.
    /// </summary>
    public class SPM053LayoutsPathRule : CodeReviewRuleBase
    {
        private static readonly Regex LayoutsPathRegex = new Regex(
            @"(?i)(?:https?://[^""'\s]+/)?/_layouts/15/(?:[a-z0-9_\-./]+)?",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex UnsafeConcatenationRegex = new Regex(
            @"(?i)(?:[""']\s*\+\s*[""']/_layouts/15/|/_layouts/15/[""']\s*\+|\b(?:location\.href|window\.open)\s*=\s*[""']/_layouts/15/|https?://[^""'\s]+/_layouts/15/)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <inheritdoc/>
        public override string RuleId => "SPM053";

        /// <inheritdoc/>
        public override string Title => "Hardcoded /_layouts/15/ Legacy Asset URLs";

        /// <inheritdoc/>
        public override string Description => "SharePoint /_layouts/15/ Layout Path Review.";

        /// <inheritdoc/>
        public override string Category => "Code Quality";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Review /_layouts/15/ references to ensure paths resolve correctly across root and subsite collections in SharePoint SE. Use SPContext.Current.Web.Url + '/_layouts/15/' or SPUtility.GetFullLayoutsUrl for reliable resolution.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType)
        {
            return fileType == FileTypeTokens.CSharp ||
                   fileType == FileTypeTokens.Aspx ||
                   fileType == FileTypeTokens.Js ||
                   fileType == "html" ||
                   fileType == "htm";
        }

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            // Do not flag third-party library internals
            if (LibraryDetector.IsThirdPartyLibrary(context, LibraryConfidence.High))
                return issues;

            var matches = LayoutsPathRegex.Matches(context.RawContent);
            foreach (Match match in matches)
            {
                if (CodeContextClassifier.IsComment(context, match.Index))
                    continue;

                int lineNumber = GetLineNumber(context.RawContent, match.Index);
                if (CodeContextClassifier.IsCommentOnlyLine(context, lineNumber))
                    continue;

                string lineText = context.Lines != null && lineNumber <= context.Lines.Length
                    ? context.Lines[lineNumber - 1]
                    : string.Empty;

                bool isUnsafeConcatenation = UnsafeConcatenationRegex.IsMatch(lineText);
                bool isHostBound = match.Value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                  match.Value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

                string confidence;
                string description;

                if (isHostBound)
                {
                    confidence = "Potential";
                    description = $"Host-bound absolute URL '{match.Value}' references /_layouts/15/. Hardcoded domain names break across environments in SharePoint SE.";
                }
                else if (isUnsafeConcatenation)
                {
                    confidence = "Potential";
                    description = $"Dynamic string concatenation with '/_layouts/15/' may fail to resolve properly under subsite hierarchies in SharePoint SE.";
                }
                else
                {
                    confidence = "Review";
                    description = $"Path references '/_layouts/15/'. Verify that this virtual path resolves under targeted SharePoint SE site collection routing (static analysis cannot prove migration failure).";
                }

                var issue = CreateIssue(context, lineNumber, "",
                    description: description,
                    recommendation: Recommendation,
                    severity: Severity.Low);

                issue.Title = Title;
                issue.Confidence = confidence;
                issue.DetectionType = "Context-Aware";
                issue.MigrationImpact = "Low risk. Valid SharePoint SE installations support /_layouts/15/ virtual directories; review is advised only to verify subsite path resolution and dynamic URL construction.";
                issue.SuggestedFix = "string layoutUrl = SPUtility.GetFullLayoutsUrl(\"customPage.aspx\");";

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
