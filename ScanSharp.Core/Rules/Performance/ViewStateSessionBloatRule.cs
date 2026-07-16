using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR097 — Detects ViewState/Session bloat (WebForms specific).
    /// </summary>
    public class ViewStateSessionBloatRule : CodeReviewRuleBase
    {
        private static readonly Regex SessionBloatPattern = new Regex(
            @"(Session|ViewState)\[.*\]\s*=\s*(new\s+([\w\.]*)*(DataTable|List|DataSet|Dictionary|Collection))", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex GridViewRepeaterPattern = new Regex(
            @"<(asp:GridView|asp:Repeater|asp:DataList)[^>]*EnableViewState=""true""", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR097";

        /// <inheritdoc/>
        public override string Description => "ViewState or Session bloat: storing complex/large objects in ViewState/Session or leaving ViewState enabled unnecessarily";

        /// <inheritdoc/>
        protected override string Recommendation => "Set EnableViewState=\"false\" or store complex objects in a database/distributed cache instead of page state.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.CSharp || fileType == FileTypeTokens.Aspx;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.FileType == FileTypeTokens.CSharp)
            {
                for (int i = 0; i < context.Lines.Length; i++)
                {
                    if (SessionBloatPattern.IsMatch(context.Lines[i]))
                    {
                        issues.Add(CreateIssue(context, i + 1, description: "Large/complex collection assigned directly to Session or ViewState. Potential bloat."));
                    }
                }
            }
            else if (context.FileType == FileTypeTokens.Aspx)
            {
                var matches = GridViewRepeaterPattern.Matches(context.RawContent);
                foreach (Match match in matches)
                {
                    issues.Add(CreateIssue(context, 1, description: "GridView/Repeater control explicitly enables ViewState. Ensure this is justified to avoid page size bloat."));
                }
            }

            return issues;
        }
    }
}
