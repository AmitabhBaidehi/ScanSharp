using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Complexity
{
    /// <summary>
    /// CR021 — Deep nesting must be avoided.
    /// Detection: [ROSLYN-AST] — Walk syntax tree and count nesting depth of control flow blocks.
    /// Reports any block where nesting depth > 4.
    /// </summary>
    public class DeepNestingRule : CodeReviewRuleBase
    {
        private const int MaxNestingDepth = 4;

        /// <inheritdoc/>
        public override string RuleId => "CR021";

        /// <inheritdoc/>
        public override string Description => $"Deep nesting exceeding {MaxNestingDepth} levels must be avoided.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use early returns, guard clauses, and extract methods to reduce nesting depth.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Complexity;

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

            foreach (var node in root.DescendantNodes())
            {
                if (IsControlFlowBlock(node))
                {
                    int depth = GetNestingDepth(node);
                    if (depth > MaxNestingDepth)
                    {
                        var lineNum = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: $"Deep nesting detected ({depth} levels). Maximum allowed is {MaxNestingDepth}."));
                    }
                }
            }

            return issues;
        }

        private static bool IsControlFlowBlock(SyntaxNode node)
        {
            return node is IfStatementSyntax ||
                   node is ForStatementSyntax ||
                   node is WhileStatementSyntax ||
                   node is ForEachStatementSyntax ||
                   node is DoStatementSyntax ||
                   node is SwitchStatementSyntax;
        }

        private static int GetNestingDepth(SyntaxNode node)
        {
            int depth = 0;
            var parent = node.Parent;

            while (parent != null)
            {
                if (IsControlFlowBlock(parent))
                    depth++;
                parent = parent.Parent;
            }

            return depth;
        }
    }
}
