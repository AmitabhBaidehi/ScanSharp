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
    /// CR072 — Prefer StringBuilder for 3+ string concatenations in a loop.
    /// Detection: [ROSLYN-AST] — finds for/foreach/while loops containing
    /// 3 or more AddAssignmentExpression (+=) with a string operand,
    /// or multiple binary + expressions on the same variable.
    /// </summary>
    public class UseStringBuilderRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR072";

        /// <inheritdoc/>
        public override string Description => "Use StringBuilder for 3+ string concatenations in a loop.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Replace string += concatenation inside loops with StringBuilder.Append() for better performance.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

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

            // Find all loop bodies
            var loops = root.DescendantNodes().Where(n =>
                n is ForStatementSyntax ||
                n is ForEachStatementSyntax ||
                n is WhileStatementSyntax ||
                n is DoStatementSyntax);

            foreach (var loop in loops)
            {
                var loopBody = GetLoopBody(loop);
                if (loopBody == null) continue;

                // Count string += operations
                var addAssignments = loopBody.DescendantNodes()
                    .OfType<AssignmentExpressionSyntax>()
                    .Where(a => a.IsKind(SyntaxKind.AddAssignmentExpression))
                    .ToList();

                // Heuristic: if there are any += that involve string concatenation
                int stringConcats = 0;
                foreach (var assign in addAssignments)
                {
                    var rightText = assign.Right.ToString();
                    // Check if right side contains string literals or string operations
                    if (rightText.Contains("\"") || rightText.Contains("ToString") ||
                        rightText.Contains("Environment.NewLine") || rightText.Contains("\\n"))
                    {
                        stringConcats++;
                    }
                }

                if (stringConcats >= 3)
                {
                    var lineNum = loop.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum,
                        description: $"Loop contains {stringConcats} string concatenations (+=). Use StringBuilder.Append() for better performance."));
                }
            }

            return issues;
        }

        private static SyntaxNode GetLoopBody(SyntaxNode loop)
        {
            if (loop is ForStatementSyntax forStmt) return forStmt.Statement;
            if (loop is ForEachStatementSyntax feStmt) return feStmt.Statement;
            if (loop is WhileStatementSyntax whileStmt) return whileStmt.Statement;
            if (loop is DoStatementSyntax doStmt) return doStmt.Statement;
            return null;
        }
    }
}
