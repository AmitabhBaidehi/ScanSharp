using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR026 — Sensitive data must not be logged.
    /// Detection: [REGEX] — Checks for logging (Log, Logger, Console.Write) 
    /// containing sensitive keywords (password, SSN, creditcard, secret, token).
    /// </summary>
    public class SensitiveDataLoggingRule : CodeReviewRuleBase
    {
        private static readonly Regex SensitiveLogPattern = new Regex(
            @"\b(Log|Logger|Console\.Write|Debug\.Write|Response\.Write).*\b(password|ssn|creditcard|secret|token)\b", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR026";

        /// <inheritdoc/>
        public override string Description => "Sensitive data must not be logged.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Remove or mask sensitive data before passing it to any logging or output stream.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (SensitiveLogPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Possible sensitive data (password, SSN, etc.) being logged or outputted."));
                }
            }

            return issues;
        }
    }
}
