using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Config
{
    /// <summary>
    /// CR058 — Disable debug in production.
    /// Detection: [REGEX] — Finds &lt;compilation debug="true"&gt; in web.config.
    /// Recommend setting debug="false" for production.
    /// </summary>
    public class CompilationDebugRule : CodeReviewRuleBase
    {
        private static readonly Regex DebugTruePattern = new Regex(
            @"<compilation\s+[^>]*debug\s*=\s*(['""])true\1", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR058";

        /// <inheritdoc/>
        public override string Description => "Debug mode must be disabled in production.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Set <compilation debug=\"false\"> in web.config to improve performance and prevent debug leaks.";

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
                if (DebugTruePattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i+1, 
                        description: "Detected <compilation debug=\"true\">. Critical overhead and risk in production environment."));
                }
            }

            return issues;
        }
    }
}
