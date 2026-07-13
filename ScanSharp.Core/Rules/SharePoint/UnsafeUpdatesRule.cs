using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// CR042 — Avoid AllowUnsafeUpdates="true".
    /// Detection: [ROSLYN-AST] — Finds any assignments of AllowUnsafeUpdates=true
    /// in SPWeb or SPSite objects.
    /// </summary>
    public class UnsafeUpdatesRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR042";

        /// <inheritdoc/>
        public override string Description => "Avoid setting AllowUnsafeUpdates to true.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Reset AllowUnsafeUpdates=false as soon as the updates are complete, or use form digests for verification.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.SharePoint;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var assignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>();

            foreach (var assignment in assignments)
            {
                var leftText = assignment.Left.ToString();
                var rightText = assignment.Right.ToString();

                if (leftText.EndsWith("AllowUnsafeUpdates") && rightText.Equals("true", System.StringComparison.OrdinalIgnoreCase))
                {
                    var lineNum = assignment.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: "Setting AllowUnsafeUpdates=true exposes the application to XSRF attacks."));
                }
            }

            return issues;
        }
    }
}
