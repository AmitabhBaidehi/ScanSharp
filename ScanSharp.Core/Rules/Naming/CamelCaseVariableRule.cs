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
    /// CR014 — Variables must use camelCase.
    /// Detection: [ROSLYN-AST] — Checks all local variable and field declarations for camelCase.
    /// Allows _ prefixes for private fields.
    /// </summary>
    public class CamelCaseVariableRule : CodeReviewRuleBase
    {
        private static readonly Regex CamelCaseRegex = new Regex(@"^[a-z_][a-zA-Z0-9]*$", RegexOptions.Compiled);

        /// <inheritdoc/>
        public override string RuleId => "CR014";

        /// <inheritdoc/>
        public override string Description => "Variables must use camelCase.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Rename variables to start with a lowercase letter and use camelCase (e.g. myVariable).";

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

            // Local variables
            foreach (var variable in root.DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                var name = variable.Identifier.Text;

                // Constant fields handled by CR017
                if (variable.Parent?.Parent is FieldDeclarationSyntax field && 
                    field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword)))
                    continue;

                if (!CamelCaseRegex.IsMatch(name))
                {
                    var line = variable.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, description: $"Variable '{name}' should use camelCase naming."));
                }
            }

            return issues;
        }
    }
}
