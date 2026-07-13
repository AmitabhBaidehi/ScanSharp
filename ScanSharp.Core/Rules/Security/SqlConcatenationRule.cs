using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR024 — Avoid SQL concatenation.
    /// Detection: [REGEX] — Finds any SQL-execution-indicating method call that
    /// includes a string concatenation using the + operator within its arguments.
    /// </summary>
    public class SqlConcatenationRule : CodeReviewRuleBase
    {
        private static readonly Regex ConcatenationPattern = new Regex(
            @"\b(SqlCommand|ExecuteQuery|ExecuteNonQuery|ExecuteScalar|ExecuteReader)\b.*\+", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR024";

        /// <inheritdoc/>
        public override string Description => "Avoid SQL concatenation in command execution.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use SqlCommand.Parameters instead of building SQL strings via concatenation.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (ConcatenationPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected concatenation within a SQL execution method call. Critical security risk."));
                }
            }

            return issues;
        }
    }
}
