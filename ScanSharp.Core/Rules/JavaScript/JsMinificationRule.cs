using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.JavaScript
{
    /// <summary>
    /// CR052 — Minify JavaScript.
    /// Detection: [REGEX] — Finds files > 5 KB that contain no minification
    /// indicators (e.g. single lines or variable compression).
    /// </summary>
    public class JsMinificationRule : CodeReviewRuleBase
    {
        private const int MinSizeKB = 5;

        /// <inheritdoc/>
        public override string RuleId => "CR052";

        /// <inheritdoc/>
        public override string Description => "JavaScript files should be minified in production.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Minify JavaScript files manually or via build-time scripts to improve page load speed.";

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

            // Heuristic for non-minified: file size > 5KB and line count > 20
            if (context.RawContent.Length > MinSizeKB * 1024 && context.Lines.Length > 20)
            {
                // Most minified files have very few lines (often just 1)
                bool looksNonMinified = context.Lines.Length > 10;
                
                if (looksNonMinified)
                {
                    issues.Add(CreateIssue(context, 1, 
                        description: $"Detected a non-minified JavaScript file of size {(float)context.RawContent.Length/1024:F2} KB."));
                }
            }

            return issues;
        }
    }
}
