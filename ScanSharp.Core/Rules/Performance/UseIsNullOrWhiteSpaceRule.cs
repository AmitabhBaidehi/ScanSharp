using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR071 — Use string.IsNullOrWhiteSpace() instead of manual null + trim checks.
    /// Detection: [REGEX] — finds patterns like:
    ///   x != null &amp;&amp; x.Trim() != ""
    ///   x == null || x.Trim() == ""  
    ///   x == null || x.Trim().Length == 0
    ///   string.IsNullOrEmpty(x.Trim())
    /// </summary>
    public class UseIsNullOrWhiteSpaceRule : CodeReviewRuleBase
    {
        private static readonly Regex ManualTrimPattern = new Regex(
            @"\.Trim\(\)\s*(\!=|==)\s*(""|String\.Empty)|\.Trim\(\)\.Length\s*(==|>)\s*0|IsNullOrEmpty\([^)]*\.Trim\(\)\)",
            RegexOptions.Compiled);

        /// <inheritdoc/>
        public override string RuleId => "CR071";

        /// <inheritdoc/>
        public override string Description => "Use string.IsNullOrWhiteSpace() instead of manual null + Trim() checks.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Replace manual null/Trim() checks with string.IsNullOrWhiteSpace(value) for clarity and correctness.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];

                if (ManualTrimPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1,
                        description: "Manual null + Trim() check detected — use string.IsNullOrWhiteSpace() instead."));
                }
            }

            return issues;
        }
    }
}
