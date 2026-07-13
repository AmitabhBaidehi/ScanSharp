using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.JavaScript
{
    /// <summary>
    /// CR050 — Avoid inline event handlers in ASPX.
    /// Detection: [REGEX] — Finds onclick, onmouseover, onblur etc. attributes
    /// on HTML or ASP elements.
    /// </summary>
    public class InlineEventHandlerRule : CodeReviewRuleBase
    {
        private static readonly Regex EventHandlerPattern = new Regex(
            @"\bon(click|mouseover|mouseout|blur|change|load)\s*=\s*([\""'])", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR050";

        /// <inheritdoc/>
        public override string Description => "Avoid inline event handlers.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use unobtrusive JavaScript (e.g. .addEventListener or jQuery .on) to attach behaviors.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.JavaScript;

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
                if (EventHandlerPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected inline event handler (onclick, onmouseover, etc.). Attach event behaviors in external JS."));
                }
            }

            return issues;
        }
    }
}
