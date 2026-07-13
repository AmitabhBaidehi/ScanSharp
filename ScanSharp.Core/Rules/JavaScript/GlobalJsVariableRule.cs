using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.JavaScript
{
    /// <summary>
    /// CR048 — No global variable pollution.
    /// Detection: [REGEX] — Finds 'var' at root level of JS file.
    /// Recommend 'let', 'const' or wrapping in an IIFE.
    /// </summary>
    public class GlobalJsVariableRule : CodeReviewRuleBase
    {
        private static readonly Regex GlobalVarPattern = new Regex(
            @"^var\s+[a-zA-Z0-9_$]+\s*(=|;)", 
            RegexOptions.Compiled | RegexOptions.Multiline);

        /// <inheritdoc/>
        public override string RuleId => "CR048";

        /// <inheritdoc/>
        public override string Description => "Avoid polluting global JavaScript namespace.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Wrap JavaScript code in an IIFE (Immediately Invoked Function Expression) to create local scope.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.JavaScript;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Js;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            var matches = GlobalVarPattern.Matches(context.RawContent);

            foreach (Match match in matches)
            {
                var lineNum = GetLineNumber(context.RawContent, match.Index);
                issues.Add(CreateIssue(context, lineNum, 
                    description: "Detected variable definition at the global scope. Pollutes window namespace."));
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
