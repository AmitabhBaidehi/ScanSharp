using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Naming
{
    /// <summary>
    /// CR017 — Constants must be uppercase.
    /// Detection: [ROSLYN-AST] — Checks all field and local declarations with "const" modifier
    /// for UPPER_SNAKE_CASE naming.
    /// </summary>
    public class UpperCaseConstantRule : CodeReviewRuleBase
    {
        private static readonly Regex UpperSnakeCaseRegex = new Regex(@"^[A-Z][A-Z0-9_]*$", RegexOptions.Compiled);

        /// <inheritdoc/>
        public override string RuleId => "CR017";

        /// <inheritdoc/>
        public override string Description => "Constants must be uppercase.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Rename constants to use UPPER_SNAKE_CASE (e.g. MAX_RETRY_COUNT).";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Naming;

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

            // Field constants
            foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
            {
                if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword)))
                {
                    foreach (var variable in field.Declaration.Variables)
                    {
                        var name = variable.Identifier.Text;
                        if (!UpperSnakeCaseRegex.IsMatch(name))
                        {
                            var lineNum = variable.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, lineNum, 
                                description: $"Constant field '{name}' should use UPPER_SNAKE_CASE."));
                        }
                    }
                }
            }

            // Local constants
            foreach (var local in root.DescendantNodes().OfType<LocalDeclarationStatementSyntax>())
            {
                if (local.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword)))
                {
                    foreach (var variable in local.Declaration.Variables)
                    {
                        var name = variable.Identifier.Text;
                        if (!UpperSnakeCaseRegex.IsMatch(name))
                        {
                            var lineNum = variable.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, lineNum, 
                                description: $"Local constant '{name}' should use UPPER_SNAKE_CASE."));
                        }
                    }
                }
            }

            return issues;
        }
    }
}
