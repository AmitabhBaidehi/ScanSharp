using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Config
{
    /// <summary>
    /// CR057 — Use custom error pages.
    /// Detection: [REGEX] — Finds &lt;customErrors mode="Off"&gt; in web.config.
    /// Recommended to be On or RemoteOnly in production.
    /// </summary>
    public class CustomErrorConfigRule : CodeReviewRuleBase
    {
        private static readonly Regex ModeOffPattern = new Regex(
            @"<customErrors\s+mode\s*=\s*(['""])Off\1", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR057";

        /// <inheritdoc/>
        public override string Description => "Custom error pages must be enabled in production.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Set <customErrors mode=\"RemoteOnly\"> in web.config to prevent leaking technical details to end users.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Config;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Config;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (ModeOffPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i+1, 
                        description: "Detected <customErrors mode=\"Off\">. Vulnerability that leaks exception details."));
                }
            }

            return issues;
        }
    }
}
