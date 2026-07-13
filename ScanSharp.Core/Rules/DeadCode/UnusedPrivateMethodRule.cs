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
    /// CR011 — Unused private methods must be removed.
    /// Detection: [ROSLYN-SEMANTIC] — Identifies private methods and uses the
    /// SemanticModel to find all internal call sites. Ignores entry points
    /// like Page_Load or Click event handlers in code-behind files.
    /// </summary>
    public class UnusedPrivateMethodRule : CodeReviewRuleBase
    {
        private static readonly string[] ExcludedEventHandlers =
        {
            "Page_Load", "Page_Init", "Page_PreRender", "Page_Unload"
        };

        /// <inheritdoc/>
        public override string RuleId => "CR011";

        /// <inheritdoc/>
        public override string Description => "Unused private methods must be removed.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Remove private methods that are declared but never called within the class.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.DeadCode;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null || context.SemanticModel is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (!IsPrivate(method.Modifiers)) continue;

                var methodName = method.Identifier.Text;

                // Typical entry points or event handlers that shouldn't be reported as "unused"
                if (IsLikelyEntryPoint(methodName)) continue;

                var symbol = context.SemanticModel.GetDeclaredSymbol(method);
                if (symbol != null)
                {
                    // Find any invocations that point to this symbol in the entire file
                    var references = root.DescendantNodes()
                        .OfType<InvocationExpressionSyntax>()
                        .Where(inv => SymbolEqualityComparer.Default.Equals(context.SemanticModel.GetSymbolInfo(inv).Symbol, symbol));

                    if (!references.Any())
                    {
                        var line = method.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, line,
                            methodName: methodName,
                            description: $"Private method '{methodName}' is declared but never used in this file."));
                    }
                }
            }

            return issues;
        }

        private static bool IsPrivate(SyntaxTokenList modifiers)
            => modifiers.Any(m => m.IsKind(SyntaxKind.PrivateKeyword)) ||
               (!modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword) ||
                                    m.IsKind(SyntaxKind.InternalKeyword) ||
                                    m.IsKind(SyntaxKind.ProtectedKeyword)));

        private static bool IsLikelyEntryPoint(string methodName)
        {
            return ExcludedEventHandlers.Contains(methodName) ||
                   methodName.EndsWith("_Click") ||
                   methodName.EndsWith("_Changed") ||
                   methodName.EndsWith("_SelectedIndexChanged");
        }
    }
}
