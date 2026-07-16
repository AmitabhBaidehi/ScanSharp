using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR025 — No hardcoded credentials.
    /// Detection: [REGEX] — Finds any hardcoded password or connection string 
    /// passwords in source code and configuration files.
    /// </summary>
    public class HardcodedCredentialsRule : CodeReviewRuleBase
    {
        private static readonly Regex CredentialPattern = new Regex(
            @"(password|pwd)\s*=\s*([""'])?[^;$""' ]{3,}([""'])?|connectionString.*(password|pwd)=[^;]+", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex SecretTokenPattern = new Regex(
            @"\b\w*(key|secret|token|apikey|iv|salt)\w*\s*=\s*[""']([a-zA-Z0-9_\-\+/=]{16,})[""']", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR025";

        /// <inheritdoc/>
        public override string Description => "No hardcoded credentials allowed.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Move credentials to a secure location like Azure Key Vault, environment variables, or encrypted configuration.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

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

                if (CredentialPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected potential hardcoded password or credential in source/config."));
                }
                else if (SecretTokenPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected potential hardcoded API key, secret token, or encryption key/IV."));
                }
            }

            return issues;
        }
    }
}
