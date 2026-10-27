using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM023 — ActiveX-Dependent Custom Controls and Scripts.
    /// Detection: [CONTEXT-AWARE] — Identifies genuine application-authored ActiveX instantiations
    /// and &lt;object classid="clsid:..."&gt; tags while filtering out third-party vendor library
    /// internals (such as legacy jQuery browser compatibility fallbacks) and commented-out code.
    /// </summary>
    public class SPM023ActiveXRule : CodeReviewRuleBase
    {
        private static readonly Regex ActiveXJsRegex = new Regex(
            @"(?i)\b(?:new\s+(?:window\.)?ActiveXObject\s*\(|(?:window\.)?ActiveXObject\b)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex ActiveXMarkupRegex = new Regex(
            @"(?i)classid\s*=\s*[""']?\s*clsid:[a-z0-9\-_]+[""']?",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <inheritdoc/>
        public override string RuleId => "SPM023";

        /// <inheritdoc/>
        public override string Title => "ActiveX-Dependent Custom Controls and Scripts";

        /// <inheritdoc/>
        public override string Description => "ActiveX-Dependent Custom Controls and Script Instantiations.";

        /// <inheritdoc/>
        public override string Category => "Client-Side";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        protected override string Recommendation =>
            "ActiveX controls are unsupported in modern browsers (Edge/Chrome) and fail in SharePoint SE. Replace ActiveX controls with HTML5 APIs, SPFx components, or standard Office Online Server viewers.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType)
        {
            return fileType == FileTypeTokens.Js ||
                   fileType == FileTypeTokens.Aspx ||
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

            // 1. Library Filter: Do NOT report third-party vendor library internals (e.g. jQuery XMLDOM fallbacks)
            var libraryCheck = LibraryDetector.Detect(context);
            if (libraryCheck.Confidence >= LibraryConfidence.High)
            {
                return issues;
            }

            // 2. Check JavaScript ActiveXObject instantiation
            if (context.FileType == FileTypeTokens.Js || context.FileType == FileTypeTokens.Aspx || context.FileType == FileTypeTokens.CSharp)
            {
                var matches = ActiveXJsRegex.Matches(context.RawContent);
                foreach (Match match in matches)
                {
                    if (CodeContextClassifier.IsComment(context, match.Index))
                        continue;

                    int lineNumber = GetLineNumber(context.RawContent, match.Index);
                    if (CodeContextClassifier.IsCommentOnlyLine(context, lineNumber))
                        continue;

                    var issue = CreateIssue(context, lineNumber, "",
                        description: "Application code instantiates legacy ActiveXObject, which is unsupported in SharePoint SE modern browser environments.",
                        recommendation: Recommendation,
                        severity: Severity.Critical);

                    issue.Title = Title;
                    issue.Confidence = "High";
                    issue.DetectionType = "Context-Aware";
                    issue.MigrationImpact = "Critical migration blocker. Internet Explorer ActiveX controls fail to render or execute in Microsoft Edge / modern SharePoint SE pages.";
                    issue.SuggestedFix = "// Replace ActiveX component with HTML5 Canvas/SVG, modern REST API, or SPFx client-side web part.";
                    
                    int lastNewline = context.RawContent.LastIndexOf('\n', Math.Max(0, match.Index - 1));
                    issue.ColumnNumber = lastNewline >= 0 ? (match.Index - lastNewline) : (match.Index + 1);

                    issues.Add(issue);
                }
            }

            // 3. Check Markup <object classid="clsid:..."> tags
            if (context.FileType == FileTypeTokens.Aspx || context.FileType == "html" || context.FileType == "htm" || context.FileType == "master")
            {
                var matches = ActiveXMarkupRegex.Matches(context.RawContent);
                foreach (Match match in matches)
                {
                    if (CodeContextClassifier.IsComment(context, match.Index))
                        continue;

                    int lineNumber = GetLineNumber(context.RawContent, match.Index);
                    if (CodeContextClassifier.IsCommentOnlyLine(context, lineNumber))
                        continue;

                    var issue = CreateIssue(context, lineNumber, "",
                        description: "Legacy HTML <object> tag specifies an ActiveX CLSID, which fails to load in modern SharePoint SE browsers.",
                        recommendation: Recommendation,
                        severity: Severity.Critical);

                    issue.Title = Title;
                    issue.Confidence = "Confirmed";
                    issue.DetectionType = "Context-Aware";
                    issue.MigrationImpact = "Critical migration blocker. Custom ActiveX control embedded in page markup will not execute on client workstations.";
                    issue.SuggestedFix = "<!-- Replace legacy ActiveX object element with modern HTML5 component or SPFx control -->";

                    int lastNewline = context.RawContent.LastIndexOf('\n', Math.Max(0, match.Index - 1));
                    issue.ColumnNumber = lastNewline >= 0 ? (match.Index - lastNewline) : (match.Index + 1);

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
