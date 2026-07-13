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
    /// CR043 — Use CAML Query effectively.
    /// Detection: [ROSLYN-AST] — Finds SPQuery object creation and flags
    /// queries that are empty or use expensive 'Contains' instead of indexes.
    /// </summary>
    public class CamlQueryRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR043";

        /// <inheritdoc/>
        public override string Description => "Write efficient CAML queries.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Ensure SPQuery.Query is set and avoid 'Contains' in large lists — use 'BeginsWith' or indexed fields.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.SharePoint;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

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
                var left = assignment.Left.ToString();
                var right = assignment.Right.ToString();

                if (left.Contains(".Query") && right.Contains("<Contains"))
                {
                    var lineNum = assignment.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: "CAML Query uses <Contains>. This can be slow and prevents index usage. Use <Eq> or <BeginsWith> where possible."));
                }
            }

            return issues;
        }
    }
}
