using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.AspNet
{
    /// <summary>
    /// CR040 — No hardcoded paths.
    /// Detection: [REGEX] — Finds hardcoded local or network file paths:
    /// "C:\", "\\server\share\", "E:\Projects".
    /// </summary>
    public class HardcodedPathRule : CodeReviewRuleBase
    {
        private static readonly Regex PathPattern = new Regex(
            @"([""'])[a-zA-Z]:\\|([""'])\\\\[a-zA-Z0-9_\-\. ]+\\", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR040";

        /// <inheritdoc/>
        public override string Description => "Avoid hardcoded local or network paths.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use VirtualPathUtility, Server.MapPath, or store root paths in AppSettings/Config.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.AspNet;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.CSharp || fileType == FileTypeTokens.Config;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (PathPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected hardcoded file system or network drive path."));
                }
            }

            return issues;
        }
    }
}
