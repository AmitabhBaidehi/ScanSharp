using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Documentation
{
    /// <summary>
    /// CR008 — Complex logic must include comments.
    /// Detection: [ROSLYN-AST] — Calculates cyclomatic complexity for each method
    /// (counting if, for, while, foreach, case, ??, &amp;&amp;, ||). If complexity > 5
    /// and no comments are found in the method body, reports an issue.
    /// </summary>
    public class MissingComplexLogicCommentRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR008";

        /// <inheritdoc/>
        public override string Description => "Complex logic must include comments.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add explanatory comments inside complex methods (complexity > 5) to explain the logic flow.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Documentation;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (method.Body == null) continue;

                int complexity = CalculateComplexity(method);
                if (complexity > 5)
                {
                    if (!HasAnyComments(method.Body))
                    {
                        var line = method.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(
                            context,
                            line,
                            methodName: method.Identifier.Text,
                            description: $"Method '{method.Identifier.Text}' has high complexity ({complexity}) but contains no explanatory comments."));
                    }
                }
            }

            return issues;
        }

        private static int CalculateComplexity(MethodDeclarationSyntax method)
        {
            int complexity = 1; // Base complexity

            var controlFlowNodes = method.DescendantNodes().Where(node =>
                node is IfStatementSyntax ||
                node is ForStatementSyntax ||
                node is WhileStatementSyntax ||
                node is ForEachStatementSyntax ||
                node is SwitchSectionSyntax ||
                node is ConditionalExpressionSyntax || // Ternary ?:
                node is BinaryExpressionSyntax binary && (
                    binary.IsKind(SyntaxKind.LogicalAndExpression) ||
                    binary.IsKind(SyntaxKind.LogicalOrExpression) ||
                    binary.IsKind(SyntaxKind.CoalesceExpression) // ??
                )
            );

            complexity += controlFlowNodes.Count();
            return complexity;
        }

        private static bool HasAnyComments(SyntaxNode node)
        {
            return node.DescendantTrivia().Any(t =>
                t.IsKind(SyntaxKind.SingleLineCommentTrivia) ||
                t.IsKind(SyntaxKind.MultiLineCommentTrivia));
        }
    }
}
