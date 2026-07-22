using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR100 — Insecure ViewState security configuration.
    /// Flags EnableViewStateMac="false" or viewStateEncryptionMode="Never".
    /// </summary>
    public class ViewStateProtectionRule : CodeReviewRuleBase
    {
        private static readonly Regex ViewStateMacRegex = new Regex(
            @"enableViewStateMac\s*=\s*[""']?false[""']?", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ViewStateEncryptRegex = new Regex(
            @"viewStateEncryptionMode\s*=\s*[""']?Never[""']?", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR100";

        /// <inheritdoc/>
        public override string Description => "Insecure ViewState security configuration: EnableViewStateMac=\"false\" or viewStateEncryptionMode=\"Never\".";

        /// <inheritdoc/>
        protected override string Recommendation => "Enable ViewState MAC validation and encryption in web.config or Page directives to prevent ViewState tampering & RCE.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.Aspx || fileType == FileTypeTokens.Config;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (string.IsNullOrWhiteSpace(context.RawContent)) return issues;

            var matchesMac = ViewStateMacRegex.Matches(context.RawContent);
            foreach (Match match in matchesMac)
            {
                int line = GetLineNumber(context.RawContent, match.Index);
                issues.Add(CreateIssue(context, line, 
                    description: "Insecure ViewState configuration: EnableViewStateMac is set to false. This allows ViewState tampering and remote code execution."));
            }

            var matchesEncrypt = ViewStateEncryptRegex.Matches(context.RawContent);
            foreach (Match match in matchesEncrypt)
            {
                int line = GetLineNumber(context.RawContent, match.Index);
                issues.Add(CreateIssue(context, line, 
                    description: "Insecure ViewState configuration: ViewStateEncryptionMode is set to Never. Ensure sensitive ViewState data is encrypted."));
            }

            return issues;
        }

        private int GetLineNumber(string content, int index)
        {
            int line = 1;
            for (int i = 0; i < index && i < content.Length; i++)
            {
                if (content[i] == '\n') line++;
            }
            return line;
        }
    }
}
