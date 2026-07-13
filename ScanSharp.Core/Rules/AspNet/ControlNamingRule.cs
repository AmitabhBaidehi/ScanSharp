using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.AspNet
{
    /// <summary>
    /// CR037 — ID naming convention for ASP.NET controls.
    /// Detection: [REGEX] — Finds controls missing the standard prefix:
    /// ID="btn...", ID="lbl...", ID="txt...", ID="gv...", etc.
    /// </summary>
    public class ControlNamingRule : CodeReviewRuleBase
    {
        private static readonly Regex ControlPattern = new Regex(
            @"<asp:(TextBox|Button|Label|GridView|Repeater|DropDownList)[^>]*\sID=""(?!(txt|btn|lbl|gv|rep|ddl))[^""]*""", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR037";

        /// <inheritdoc/>
        public override string Description => "Control ID naming convention Violation.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use standard prefixes: btn (Button), lbl (Label), txt (TextBox), gv (GridView), ddl (DropDownList).";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.AspNet;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.Aspx;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            for (int i = 0; i < context.Lines.Length; i++)
            {
                var line = context.Lines[i];
                if (ControlPattern.IsMatch(line))
                {
                    issues.Add(CreateIssue(context, i + 1, 
                        description: "Detected ASP.NET control ID missing its standard prefix (btn, txt, lbl, etc.)."));
                }
            }

            return issues;
        }
    }
}
