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
    /// CR045 — SPList.GetItemById slow.
    /// Detection: [ROSLYN-AST] — Finds SPList.GetItemById calls inside loops.
    /// Recommend using SPList.GetItems(SPQuery) instead of GetItemById for multiple items.
    /// </summary>
    public class GetItemByIdRule : CodeReviewRuleBase
    {
        private const string GetItemMethod = ".GetItemById(";

        /// <inheritdoc/>
        public override string RuleId => "CR045";

        /// <inheritdoc/>
        public override string Description => "Avoid calling GetItemById inside a loop.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use SPList.GetItems with an SPQuery to fetch all needed items in one call instead of GetItemById in a loop.";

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
            var loops = root.DescendantNodes().Where(node => 
                node is ForStatementSyntax || 
                node is ForEachStatementSyntax || 
                node is WhileStatementSyntax);

            foreach (var loop in loops)
            {
                var loopBody = GetLoopBody(loop);
                if (loopBody == null) continue;

                var getItems = loopBody.DescendantNodes().OfType<InvocationExpressionSyntax>()
                                        .Where(inv => inv.ToString().Contains(GetItemMethod));

                foreach (var call in getItems)
                {
                    var lineNum = call.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: "SPList.GetItemById() called inside a loop. Fetch multiple items with single SPQuery call."));
                }
            }

            return issues;
        }

        private static SyntaxNode GetLoopBody(SyntaxNode loop)
        {
            if (loop is ForStatementSyntax forStmt)     return forStmt.Statement;
            if (loop is ForEachStatementSyntax feStmt) return feStmt.Statement;
            if (loop is WhileStatementSyntax whileStmt) return whileStmt.Statement;
            return null;
        }
    }
}
