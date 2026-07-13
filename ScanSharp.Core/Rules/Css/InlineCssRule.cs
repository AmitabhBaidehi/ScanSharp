using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Css
{
    /// <summary>
    /// CR054 — Inline CSS must be avoided.
    /// Detection: [REGEX] — Finds 'style="..."' attributes in ASPX/HTML.
    /// </summary>
    public class InlineCssRule : CodeReviewRuleBase
    {
        private static readonly Regex InlineStylePattern = new Regex(
            @"\bstyle\s*=\s*(['""])[^'""].*?\1", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR054";

        /// <inheritdoc/>
        public override string Description => "Avoid inline CSS styles.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Move styles into external .css files or <style> tags for reusability.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Css;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Aspx;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (InlineStylePattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected inline CSS style. Use external classes instead."));
                }
            }

            return issues;
        }
    }
}
