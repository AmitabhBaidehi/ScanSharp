using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR032 — Avoid large ViewState.
    /// Detection: [REGEX] — Finds GridView/Repeater without EnableViewState="false"
    /// or large objects assigned to ViewState in code-behind.
    /// </summary>
    public class LargeViewStateRule : CodeReviewRuleBase
    {
        private static readonly Regex ViewStatePattern = new Regex(
            @"(Session|ViewState)\[.*\]\s*=\s*(new\s+([\w\.]*)*(DataTable|List|DataSet|Dictionary|Collection))", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex AspxViewStateMissing = new Regex(
            @"<(asp:GridView|asp:Repeater|asp:DataList)(?!.*EnableViewState=""false"")", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR032";

        /// <inheritdoc/>
        public override string Description => "Avoid ViewState/Session bloat by storing large/complex objects in ViewState/Session or leaving ViewState enabled unnecessarily";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Set EnableViewState=\"false\" on controls that do not need to persist state, or store large datasets in Session/Cache.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.Aspx || fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.FileType == FileTypeTokens.Aspx)
            {
                var matches = AspxViewStateMissing.Matches(context.RawContent);
                foreach (Match match in matches)
                {
                    issues.Add(CreateIssue(context, 1, description: "GridView/Repeater control found with ViewState enabled by default. Performance impact."));
                }
            }
            else if (context.FileType == FileTypeTokens.CSharp)
            {
                for (int i = 0; i < context.Lines.Length; i++)
                {
                    if (ViewStatePattern.IsMatch(context.Lines[i]))
                    {
                        issues.Add(CreateIssue(context, i + 1, description: "Detected large object (DataTable/List) being stored in ViewState. Increased page size."));
                    }
                }
            }

            return issues;
        }
    }
}
