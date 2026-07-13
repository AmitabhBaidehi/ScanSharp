using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.DeadCode
{
    /// <summary>
    /// CR010 — Unused local variables must be removed.
    /// Detection: [ROSLYN-SEMANTIC] — Identifies local variable declarations
    /// and uses the SemanticModel to count references within the method.
    /// </summary>
    public class UnusedVariableRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR010";

        /// <inheritdoc/>
        public override string Description => "Unused variables must be removed.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Remove variables that are declared but never used after assignment.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.DeadCode;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null || context.SemanticModel is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            foreach (var variable in root.DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                var symbol = context.SemanticModel.GetDeclaredSymbol(variable);
                if (symbol is ILocalSymbol localSymbol)
                {
                    // Find all references to this symbol in the local scope
                    var references = root.DescendantNodes()
                        .OfType<IdentifierNameSyntax>()
                        .Where(id => SymbolEqualityComparer.Default.Equals(context.SemanticModel.GetSymbolInfo(id).Symbol, symbol));

                    // If zero references (other than declaration itself), it's unused
                    if (!references.Any())
                    {
                        var line = variable.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, line, description: $"Variable '{variable.Identifier.Text}' is declared but never used."));
                    }
                }
            }

            return issues;
        }
    }
}
