using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM020 — Legacy jQuery (1.x/2.x) in WebParts.
    /// Multi-signal client-side analysis:
    /// - Evaluates jQuery version in script src attributes, bundles, and comments.
    /// - Masks internal polyfills and custom company libraries.
    /// </summary>
    public class SPM020JQueryVersionRule : CodeReviewRuleBase
    {
        private static readonly Regex JQueryVersionRegex = new Regex(
            @"(?i)\bjquery[.-]?(1\.[0-9.]+|2\.[0-9.]+)(\.min)?\.js\b",
            RegexOptions.Compiled);

        private static readonly Regex JQueryHeaderRegex = new Regex(
            @"(?i)\/\*!?[ \t]*jQuery\s+v(1\.[0-9.]+|2\.[0-9.]+)",
            RegexOptions.Compiled);

        /// <inheritdoc/>
        public override string RuleId => "SPM020";

        /// <inheritdoc/>
        public override string Title => "Legacy jQuery (1.x/2.x) in WebParts";

        /// <inheritdoc/>
        public override string Description =>
            "Legacy jQuery 1.x/2.x references contain known cross-site scripting (XSS) vulnerabilities and conflict with modern SharePoint SE Fluent UI components.";

        /// <inheritdoc/>
        public override string Category => "Client-Side";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override string OfficialReference => "Customizing modern SharePoint experiences with SPFx (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/sharepoint/dev/spfx/web-parts/get-started/build-a-hello-world-web-part";

        /// <inheritdoc/>
        public override string PlatformStatus => "Supported but discouraged";

        /// <inheritdoc/>
        public override string OperationalImpact => "Modernization";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Upgrade to the currently approved supported jQuery version (3.6+) after compatibility testing, or replace with vanilla TypeScript/React components.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) =>
            fileType == FileTypeTokens.Js || fileType == FileTypeTokens.Aspx || fileType == "html";

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            // Check if file itself is a detected library or polyfill
            if (LibraryDetector.IsThirdPartyLibrary(context) &&
                context.FileName.IndexOf("jquery", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var match = JQueryVersionRegex.Match(context.FileName);
                if (match.Success)
                {
                    var issue = CreateIssue(context, 1, "",
                        description: $"Legacy jQuery library file '{context.FileName}' detected (version {match.Groups[1].Value}). Contains known security vulnerabilities.",
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.Confidence = "Confirmed";
                    issue.DetectionType = "Context-Aware";
                    issue.MigrationImpact = "Medium/High modernization risk. Legacy jQuery 1.x/2.x causes DOM conflicts with SharePoint SE modern experience.";
                    issue.FindingSubtype = "LegacyJQueryBundle";
                    issue.EvidenceNotes = $"Filename '{context.FileName}' matches legacy jQuery version pattern v{match.Groups[1].Value}.";

                    issues.Add(issue);
                    return issues;
                }
            }

            // Check script references within ASPX / HTML / JS content
            var matches = JQueryVersionRegex.Matches(context.RawContent);
            foreach (Match m in matches)
            {
                if (CodeContextClassifier.IsComment(context, m.Index))
                    continue;

                int line = GetLineNumber(context.RawContent, m.Index);
                var issue = CreateIssue(context, line, "",
                    description: $"Legacy jQuery reference '{m.Value}' detected. Version {m.Groups[1].Value} is obsolete.",
                    recommendation: Recommendation,
                    severity: Severity.High);

                issue.Title = Title;
                issue.Confidence = "High";
                issue.DetectionType = "Context-Aware";
                issue.MigrationImpact = "Modernization risk. Migrate to jQuery 3.6+ or modern vanilla JS/SPFx components.";
                issue.FindingSubtype = "LegacyJQueryScriptReference";
                issue.EvidenceNotes = $"Script reference '{m.Value}' identified at line {line}.";

                issues.Add(issue);
            }

            // Check header comments in JS files
            if (issues.Count == 0 && context.FileType == FileTypeTokens.Js)
            {
                var headerMatch = JQueryHeaderRegex.Match(context.RawContent);
                if (headerMatch.Success)
                {
                    int line = GetLineNumber(context.RawContent, headerMatch.Index);
                    var issue = CreateIssue(context, line, "",
                        description: $"jQuery library header indicates legacy version {headerMatch.Groups[1].Value}.",
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.Confidence = "High";
                    issue.DetectionType = "Context-Aware";
                    issue.FindingSubtype = "LegacyJQueryHeaderComment";
                    issue.EvidenceNotes = $"File header contains '{headerMatch.Value}'.";

                    issues.Add(issue);
                }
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
