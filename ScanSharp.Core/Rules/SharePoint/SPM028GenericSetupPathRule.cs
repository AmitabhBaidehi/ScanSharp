using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM028 — GenericSetupPath and Legacy ISAPI Path References.
    /// Detection: [CONTEXT-AWARE] — Identifies usage of SPUtility.GetGenericSetupPath,
    /// SPUtility.GetVersionedGenericSetupPath, and hardcoded /ISAPI/14 or /ISAPI/15 filesystem paths.
    /// Does NOT flag standard /_layouts/15/ application URLs (which are handled by SPM053).
    /// </summary>
    public class SPM028GenericSetupPathRule : CodeReviewRuleBase
    {
        private static readonly Regex GenericSetupPathRegex = new Regex(
            @"(?i)(?:SPUtility\.(?:GetGenericSetupPath|GetVersionedGenericSetupPath)\s*\(|/ISAPI/(?:14|15)/|/_vti_bin/(?:14|15)/)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <inheritdoc/>
        public override string RuleId => "SPM028";

        /// <inheritdoc/>
        public override string Title => "Legacy GenericSetupPath or Hardcoded ISAPI Path References";

        /// <inheritdoc/>
        public override string Description => "Legacy GenericSetupPath or Hardcoded Versioned ISAPI Path References.";

        /// <inheritdoc/>
        public override string Category => "Full-Trust";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Audit SPUtility.GetGenericSetupPath calls and legacy /ISAPI/15 versioned path dependencies. Ensure path calculations resolve to SharePoint SE 16 hive locations.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType)
        {
            return fileType == FileTypeTokens.CSharp ||
                   fileType == FileTypeTokens.Aspx ||
                   fileType == FileTypeTokens.Js;
        }

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            var matches = GenericSetupPathRegex.Matches(context.RawContent);
            foreach (Match match in matches)
            {
                if (CodeContextClassifier.IsComment(context, match.Index))
                    continue;

                int lineNumber = GetLineNumber(context.RawContent, match.Index);
                if (CodeContextClassifier.IsCommentOnlyLine(context, lineNumber))
                    continue;

                var issue = CreateIssue(context, lineNumber, "",
                    description: $"Code references legacy '{match.Value.Trim()}' GenericSetupPath or versioned ISAPI path.",
                    recommendation: Recommendation,
                    severity: Severity.Medium);

                issue.Title = Title;
                issue.Confidence = "High";
                issue.DetectionType = "Context-Aware";
                issue.MigrationImpact = "Medium risk. Legacy GenericSetupPath API or versioned ISAPI paths may point to obsolete 14/15 hive directories instead of SharePoint SE locations.";
                issue.SuggestedFix = "string path = SPUtility.GetGenericSetupPath(@\"TEMPLATE\\LAYOUTS\");";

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
