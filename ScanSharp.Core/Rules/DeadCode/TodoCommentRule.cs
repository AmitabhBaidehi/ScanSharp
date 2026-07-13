using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.DeadCode
{
    /// <summary>
    /// CR013 — TODO comments must not remain.
    /// Detection: [REGEX] — Finds each line containing a TODO comment.
    /// Applies to: cs, js, aspx, css.
    /// </summary>
    public class TodoCommentRule : CodeReviewRuleBase
    {
        private static readonly Regex TodoPattern = new Regex(@"(//|<!--|/\*)\s*TODO", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR013";

        /// <inheritdoc/>
        public override string Description => "TODO comments must not remain.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Resolve all TODO items and remove the comment, or track them in a proper issue tracker.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.DeadCode;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) =>
            fileType == FileTypeTokens.CSharp ||
            fileType == FileTypeTokens.Js ||
            fileType == FileTypeTokens.Aspx ||
            fileType == FileTypeTokens.Css;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (TodoPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, description: "Detected TODO comment. This should be resolved or tracked formally."));
                }
            }

            return issues;
        }
    }
}
