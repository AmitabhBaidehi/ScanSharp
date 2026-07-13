using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.JavaScript
{
    /// <summary>
    /// CR049 — Avoid eval().
    /// Detection: [REGEX] — Finds 'eval(' calls in JS.
    /// Recommend alternative parsing (JSON.parse) or function mapping.
    /// </summary>
    public class JsEvalRule : CodeReviewRuleBase
    {
        private static readonly Regex EvalPattern = new Regex(
            @"\beval\(", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR049";

        /// <inheritdoc/>
        public override string Description => "Avoid 'eval()' in JavaScript.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Replace 'eval()' with secure alternatives. Use JSON.parse() or a dictionary to map strings to functions.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.JavaScript;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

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
                if (EvalPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Use of 'eval()' detected. Critical security vulnerability and performance bottleneck."));
                }
            }

            return issues;
        }
    }
}
