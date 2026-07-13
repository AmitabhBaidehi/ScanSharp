using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Css
{
    /// <summary>
    /// CR056 — Use descriptive CSS class names.
    /// Detection: [REGEX] — Finds class names that are too short (&lt; 3 chars)
    /// or generic like .a, .b, .c, .test, .example.
    /// </summary>
    public class CssNamingRule : CodeReviewRuleBase
    {
        private static readonly Regex ClassPattern = new Regex(
            @"\.([a-zA-Z0-9_\- ]+)\s*\{", 
            RegexOptions.Compiled);

        private static readonly string[] WeakNames = { "test", "example", "tmp", "foo", "bar" };

        /// <inheritdoc/>
        public override string RuleId => "CR056";

        /// <inheritdoc/>
        public override string Description => "Use descriptive CSS class names.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Give CSS classes semantic and specific names (e.g. .investigation-header) to improve readability.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Css;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Css;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            var matches = ClassPattern.Matches(context.RawContent);

            foreach (Match match in matches)
            {
                var className = match.Groups[1].Value.Trim();
                if (className.Length < 3 || WeakNames.Contains(className.ToLower()))
                {
                    issues.Add(CreateIssue(context, GetLineNumber(context.RawContent, match.Index),
                        description: "Poor CSS class naming: '." + className + "'. Provide more descriptive names."));
                }
            }

            return issues;
        }

        private static int GetLineNumber(string text, int index)
        {
            int line = 1;
            for (int i = 0; i < index; i++)
            {
                if (text[i] == '\n') line++;
            }
            return line;
        }
    }
}
