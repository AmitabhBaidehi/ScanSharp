using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Config
{
    /// <summary>
    /// CR060 — No local database connection strings.
    /// Detection: [REGEX] — Finds connection strings using (local), localhost, 
    /// or 127.0.0.1 in web.config.
    /// </summary>
    public class LocalConnectionStringRule : CodeReviewRuleBase
    {
        private static readonly Regex LocalDbPattern = new Regex(
            @"\b(Server|Data Source)\s*=\s*(\(local\)|localhost|127\.0\.0\.1|[\. ]+;|[\. ]+[\r\n])", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR060";

        /// <inheritdoc/>
        public override string Description => "Avoid hardcoded local database connection strings.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Configure environment-specific connection strings via web.config transformations or Azure App Service settings.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Config;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Config;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (LocalDbPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected a local database connection string (localhost, (local), etc.)."));
                }
            }

            return issues;
        }
    }
}
