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
    /// CR001 — Public methods must contain XML summary comments.
    /// Detection: [ROSLYN-AST] — finds MethodDeclarationSyntax with "public"
    /// modifier and checks leading trivia for a &lt;summary&gt; XML doc comment.
    /// </summary>
    public class MissingXmlSummaryRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR001";

        /// <inheritdoc/>
        public override string Description => "Public methods must contain XML summary comments.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add /// <summary> XML documentation above every public method signature.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Documentation;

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

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (!IsPublic(method.Modifiers)) continue;

                if (!HasXmlSummary(method.GetLeadingTrivia()))
                {
                    var lineNumber = method.GetLocation()
                        .GetLineSpan().StartLinePosition.Line + 1;

                    var enclosingClass = method.Ancestors()
                        .OfType<ClassDeclarationSyntax>()
                        .FirstOrDefault()?.Identifier.Text ?? string.Empty;

                    issues.Add(CreateIssue(
                        context,
                        lineNumber,
                        methodName: method.Identifier.Text,
                        description: $"Public method '{method.Identifier.Text}' in '{enclosingClass}' is missing XML <summary> documentation."));
                }
            }

            return issues;
        }

        private static bool IsPublic(SyntaxTokenList modifiers)
            => modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword));

        internal static bool HasXmlSummary(SyntaxTriviaList trivia)
            => trivia.Any(t =>
                t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));
    }
}
