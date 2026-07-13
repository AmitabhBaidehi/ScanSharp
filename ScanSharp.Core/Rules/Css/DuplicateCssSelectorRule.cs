using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Css
{
    /// <summary>
    /// CR055 — Duplicate CSS selectors.
    /// Detection: [REGEX] — Finds identical selectors with their own rule blocks.
    /// </summary>
    public class DuplicateCssSelectorRule : CodeReviewRuleBase
    {
        private static readonly Regex SelectorPattern = new Regex(
            @"(^|[}\s])([#\.a-zA-Z0-9_\- ]+)\s*\{", 
            RegexOptions.Compiled | RegexOptions.Multiline);

        /// <inheritdoc/>
        public override string RuleId => "CR055";

        /// <inheritdoc/>
        public override string Description => "Avoid duplicate CSS selectors.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Combine rules for the same selector into a single block to reduce CSS size.";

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
            var selectorsFound = new Dictionary<string, int>();

            var matches = SelectorPattern.Matches(context.RawContent);

            foreach (Match match in matches)
            {
                var selector = match.Groups[2].Value.Trim();
                if (string.IsNullOrEmpty(selector)) continue;

                if (selectorsFound.TryGetValue(selector, out int lineNum))
                {
                    issues.Add(CreateIssue(context, GetLineNumber(context.RawContent, match.Index), 
                        description: $"Detected duplicate selector '{selector}'. (Earlier occurrence on line {lineNum})"));
                }
                else
                {
                    selectorsFound[selector] = GetLineNumber(context.RawContent, match.Index);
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
