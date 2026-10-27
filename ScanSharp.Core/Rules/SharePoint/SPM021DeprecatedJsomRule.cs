using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM021 — Deprecated SharePoint JSOM Usage.
    /// Granular client-side analysis distinguishing:
    /// - LegacyScriptLoader (SP.SOD.executeFunc, SP.SOD.loadMultiple)
    /// - ClassicModalDialog (SP.UI.ModalDialog.showModalDialog)
    /// - ClassicJsomData (SP.ClientContext in classic script)
    /// </summary>
    public class SPM021DeprecatedJsomRule : CodeReviewRuleBase
    {
        private static readonly Regex JsomMethodRegex = new Regex(
            @"(?i)\b(SP\.SOD\.(?:executeFunc|loadMultiple|registerSod)|SP\.UI\.ModalDialog\.(?:showModalDialog|commonModalDialogOpen|OpenPopUpPage))\b",
            RegexOptions.Compiled);

        /// <inheritdoc/>
        public override string RuleId => "SPM021";

        /// <inheritdoc/>
        public override string Title => "Deprecated SharePoint JSOM Usage";

        /// <inheritdoc/>
        public override string Description =>
            "Deprecated SharePoint JSOM APIs (SP.SOD, SP.UI.ModalDialog) fail to execute in SharePoint SE modern page layouts.";

        /// <inheritdoc/>
        public override string Category => "Client-Side";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override string OfficialReference => "Migrate classic customizations to modern SharePoint (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/sharepoint/dev/solution-guidance/modern-experience-customizations";

        /// <inheritdoc/>
        public override string PlatformStatus => "Deprecated";

        /// <inheritdoc/>
        public override string OperationalImpact => "Modernization";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Refactor to modern SharePoint REST API, Microsoft Graph, or SPFx dialog components.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) =>
            fileType == FileTypeTokens.Js || fileType == FileTypeTokens.Aspx || fileType == "html";

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            var matches = JsomMethodRegex.Matches(context.RawContent);
            foreach (Match match in matches)
            {
                if (CodeContextClassifier.IsComment(context, match.Index))
                    continue;

                int line = GetLineNumber(context.RawContent, match.Index);
                string token = match.Value;

                string subtype;
                string specificRec;
                string specificDesc;

                if (token.IndexOf("SP.SOD", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    subtype = "LegacyScriptLoader";
                    specificDesc = $"Classic SharePoint Script-On-Demand loader '{token}' detected. SP.SOD is unavailable in modern SE page containers.";
                    specificRec = "Replace SP.SOD script loader with modern ES module imports, SPFx module loading, or Webpack bundling.";
                }
                else if (token.IndexOf("ModalDialog", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    subtype = "ClassicModalDialog";
                    specificDesc = $"Classic SharePoint modal dialog '{token}' detected. Modal popups do not render properly in responsive modern SE layouts.";
                    specificRec = "Replace SP.UI.ModalDialog with Fluent UI React Dialog (@fluentui/react) or standard modern modal components.";
                }
                else
                {
                    subtype = "ClassicJsomApi";
                    specificDesc = $"Deprecated SharePoint JSOM API '{token}' detected.";
                    specificRec = Recommendation;
                }

                var issue = CreateIssue(context, line, "",
                    description: specificDesc,
                    recommendation: specificRec,
                    severity: Severity.Medium);

                issue.Title = Title;
                issue.Confidence = "High";
                issue.DetectionType = "Context-Aware";
                issue.MigrationImpact = "Modernization risk. Classic JSOM components fail to render or initialize in modern page layouts.";
                issue.FindingSubtype = subtype;
                issue.EvidenceNotes = $"Invocation of '{token}' at line {line}.";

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
