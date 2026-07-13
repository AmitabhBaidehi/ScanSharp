using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Css
{
    /// <summary>
    /// CR053 — Avoid !important in CSS.
    /// Detection: [REGEX] — Finds any CSS rule including the '!important' override.
    /// </summary>
    public class CssImportantRule : CodeReviewRuleBase
    {
        private static readonly Regex ImportantPattern = new Regex(
            @"!important\b", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR053";

        /// <inheritdoc/>
        public override string Description => "Avoid using !important in CSS.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Resolve CSS issues by increasing selector specificity instead of overriding with !important.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Css;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.Css || fileType == FileTypeTokens.Aspx;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (ImportantPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected !important marker. Impacts maintainability."));
                }
            }

            return issues;
        }
    }
}
