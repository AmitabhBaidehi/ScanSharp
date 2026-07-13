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
    /// CR065 — Use 'var' for obvious type declarations.
    /// Detection: [ROSLYN-AST] — finds local variable declarations with explicit type
    /// where the right-hand side is an object creation expression making the type obvious.
    /// Example: List&lt;string&gt; list = new List&lt;string&gt;() → should use var.
    /// </summary>
    public class UseVarForObviousTypeRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR065";

        /// <inheritdoc/>
        public override string Description => "Use 'var' when the type is obvious from the right-hand side.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Replace the explicit type with 'var' when the right side is a new expression (e.g. var list = new List<string>()).";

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

            foreach (var localDecl in root.DescendantNodes().OfType<LocalDeclarationStatementSyntax>())
            {
                // Skip 'var' declarations and 'const' declarations
                if (localDecl.Declaration.Type.IsVar) continue;
                if (localDecl.Modifiers.Any(SyntaxKind.ConstKeyword)) continue;

                foreach (var variable in localDecl.Declaration.Variables)
                {
                    // Only flag when RHS is 'new SomeType(...)' — type is obvious
                    if (variable.Initializer?.Value is ObjectCreationExpressionSyntax creation)
                    {
                        var declaredType = localDecl.Declaration.Type.ToString();
                        var createdType = creation.Type.ToString();

                        // Only flag when the declared type matches the created type
                        if (declaredType == createdType)
                        {
                            var lineNum = localDecl.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, lineNum,
                                description: $"Use 'var' instead of explicit '{declaredType}' — the type is obvious from 'new {createdType}()'."));
                        }
                    }
                }
            }

            return issues;
        }
    }
}
