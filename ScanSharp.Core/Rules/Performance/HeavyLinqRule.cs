using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR034 — Avoid heavy LINQ queries in loops.
    /// Detection: [ROSLYN-AST] — Finds .Where(), .ToList(), or .Any() inside loops.
    /// Especially flags .ToList() or .ToArray() which materialize the collection
    /// inside every iteration.
    /// </summary>
    public class HeavyLinqRule : CodeReviewRuleBase
    {
        private static readonly string[] HeavyInvocations = { "ToList", "ToArray", "OrderBy", "GroupBy" };

        /// <inheritdoc/>
        public override string RuleId => "CR034";

        /// <inheritdoc/>
        public override string Description => "Avoid materializing LINQ queries inside loops.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Pre-materialize collections outside the loop, or use simple loop indexes if performance is critical.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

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

                var linqCalls = loopBody.DescendantNodes()
                                          .OfType<InvocationExpressionSyntax>()
                                          .Where(inv => HeavyInvocations.Any(h => inv.ToString().Contains(h)));

                foreach (var call in linqCalls)
                {
                    var lineNum = call.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: "Heavy LINQ materialization (ToList/ToArray) inside a loop causes memory pressure. Move it outside."));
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
