using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.JavaScript
{
    /// <summary>
    /// CR051 — Avoid console.log() in production code.
    /// Detection: [REGEX] — Finds 'console.log(' calls in JS.
    /// </summary>
    public class JsConsoleLogRule : CodeReviewRuleBase
    {
        private static readonly Regex ConsoleLogPattern = new Regex(
            @"\bconsole\.log\(", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR051";

        /// <inheritdoc/>
        public override string Description => "Remove 'console.log' statements from production code.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Remove development logging statements before deployment or use a robust client-side logging library.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.JavaScript;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.Js || fileType == FileTypeTokens.Aspx;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (ConsoleLogPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected 'console.log' call."));
                }
            }

            return issues;
        }
    }
}
