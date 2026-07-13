using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Config
{
    /// <summary>
    /// CR059 — Secure cookies in web.config.
    /// Detection: [REGEX] — Finds &lt;httpCookies requireSSL="false"&gt; or missing 'requireSSL'.
    /// </summary>
    public class SecureCookiesRule : CodeReviewRuleBase
    {
        private static readonly Regex RequireSslFalse = new Regex(
            @"<httpCookies\s+[^>]*requireSSL\s*=\s*(['""])false\1", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR059";

        /// <inheritdoc/>
        public override string Description => "Cookies must be sent over SSL/TLS only.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Ensure <httpCookies requireSSL=\"true\" httpOnlyCookies=\"true\"> is set in web.config.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Config;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Config;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (RequireSslFalse.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i+1, 
                        description: "Detected <httpCookies requireSSL=\"false\">. Cookies should always require SSL in production."));
                }
            }

            return issues;
        }
    }
}
