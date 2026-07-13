using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// CR046 — SharePoint folder path handling.
    /// Detection: [REGEX] — Finds hardcoded SharePoint root paths:
    /// "/Lists/", "/SiteAssets/", "/_layouts/". 
    /// Recommend SPWeb.Url or relative URL instead.
    /// </summary>
    public class SharePointPathRule : CodeReviewRuleBase
    {
        private static readonly Regex SharePointPathPattern = new Regex(
            @"(/Lists/|/_layouts/|/SiteAssets/|/Style Library/)", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR046";

        /// <inheritdoc/>
        public override string Description => "Avoid hardcoded SharePoint specific paths.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use SPWeb.ServerRelativeUrl or SPWeb.Url to build dynamic SharePoint paths instead of hardcoded strings.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.SharePoint;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.CSharp || fileType == FileTypeTokens.Js;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (SharePointPathPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected hardcoded SharePoint path (Lists, _layouts, etc.). Use relative paths or SPWeb instance properties."));
                }
            }

            return issues;
        }
    }
}
