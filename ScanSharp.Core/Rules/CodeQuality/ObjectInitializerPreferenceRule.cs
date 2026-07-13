using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.CodeQuality
{
    /// <summary>
    /// CR066 — Prefer object initializers over separate property assignments.
    /// Detection: [ROSLYN-AST] — looks for patterns where a local variable is created
    /// via 'new T()' without an initializer, followed by 3+ consecutive property
    /// assignments on that variable.
    /// </summary>
    public class ObjectInitializerPreferenceRule : CodeReviewRuleBase
    {
        private const int MinAssignments = 3;

        /// <inheritdoc/>
        public override string RuleId => "CR066";

        /// <inheritdoc/>
        public override string Description => "Prefer object initializers over separate property assignments.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use object initializer syntax: var obj = new MyClass { Prop1 = val1, Prop2 = val2 };";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.CodeQuality;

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

            // Look at each block (method body, constructor, etc.)
            foreach (var block in root.DescendantNodes().OfType<BlockSyntax>())
            {
                var statements = block.Statements.ToList();

                for (int i = 0; i < statements.Count; i++)
                {
                    // Check for: var/Type x = new T()  (without object initializer)
                    if (!(statements[i] is LocalDeclarationStatementSyntax localDecl))
                        continue;

                    foreach (var variable in localDecl.Declaration.Variables)
                    {
                        if (!(variable.Initializer?.Value is ObjectCreationExpressionSyntax creation))
                            continue;

                        // Skip if already using object initializer
                        if (creation.Initializer != null) continue;

                        var varName = variable.Identifier.Text;
                        int assignmentCount = 0;

                        // Count consecutive property assignments: varName.Prop = value;
                        for (int j = i + 1; j < statements.Count; j++)
                        {
                            if (statements[j] is ExpressionStatementSyntax exprStmt &&
                                exprStmt.Expression is AssignmentExpressionSyntax assignment &&
                                assignment.Left is MemberAccessExpressionSyntax memberAccess &&
                                memberAccess.Expression is IdentifierNameSyntax id &&
                                id.Identifier.Text == varName)
                            {
                                assignmentCount++;
                            }
                            else
                            {
                                break; // Non-assignment breaks the sequence
                            }
                        }

                        if (assignmentCount >= MinAssignments)
                        {
                            var lineNum = localDecl.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, lineNum,
                                description: $"Variable '{varName}' has {assignmentCount} consecutive property assignments — use object initializer syntax instead."));
                        }
                    }
                }
            }

            return issues;
        }
    }
}
