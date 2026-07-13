using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.AspNet
{
    /// <summary>
    /// CR036 — Inline scripts must be avoided.
    /// Detection: [REGEX] — Finds &lt;script&gt; tags in ASPX that contain 
    /// body content instead of a 'src' attribute.
    /// </summary>
    public class InlineScriptRule : CodeReviewRuleBase
    {
        private static readonly Regex InlineScriptRegex = new Regex(
            @"<script\b(?![^>]*src=)[^>]*>([\s\S]*?)<\/script>", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR036";

        /// <inheritdoc/>
        public override string Description => "Avoid using inline scripts in ASPX pages.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Move JavaScript into external .js files to enable caching and better maintainability.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.AspNet;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Aspx;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            var matches = InlineScriptRegex.Matches(context.RawContent);

            foreach (Match match in matches)
            {
                // Only flags if script body is not whitespace and is more than 10 chars
                if (match.Groups[1].Value.Trim().Length > 10)
                {
                    issues.Add(CreateIssue(context, 1, 
                        description: "Detected inline script block. Move this to an external .js file."));
                }
            }

            return issues;
        }
    }
}
