using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.JavaScript
{
    /// <summary>
    /// CR047 — Use strict mode in JS.
    /// Detection: [REGEX] — Finds 'use strict' string literal at top of file.
    /// </summary>
    public class JsStrictModeRule : CodeReviewRuleBase
    {
        private static readonly string UseStrict = "'use strict'";
        private static readonly string UseStrict2 = "\"use strict\"";

        /// <inheritdoc/>
        public override string RuleId => "CR047";

        /// <inheritdoc/>
        public override string Description => "JavaScript files should use 'use strict'.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add 'use strict'; at the top of every global or function scope to enable stricter error checking.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.JavaScript;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Js;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (!context.RawContent.Contains(UseStrict) && !context.RawContent.Contains(UseStrict2))
            {
                issues.Add(CreateIssue(context, 1, 
                    description: "Missing 'use strict'; at the file level."));
            }

            return issues;
        }
    }
}
