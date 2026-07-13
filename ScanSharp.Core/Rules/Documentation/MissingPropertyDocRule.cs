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
    /// CR006 — Public properties must contain XML documentation.
    /// Detection: [ROSLYN-AST] — finds all PropertyDeclarationSyntax with "public"
    /// modifier and checks leading trivia for an XML doc comment.
    /// </summary>
    public class MissingPropertyDocRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR006";

        /// <inheritdoc/>
        public override string Description => "Public properties must contain XML documentation.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add /// <summary> above each public property to describe its purpose and usage.";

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

            foreach (var prop in context.SyntaxTree.GetRoot()
                                         .DescendantNodes()
                                         .OfType<PropertyDeclarationSyntax>())
            {
                if (!IsPublic(prop.Modifiers)) continue;

                if (!HasXmlDoc(prop.GetLeadingTrivia()))
                {
                    var line = prop.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line,
                        description: $"Public property '{prop.Identifier.Text}' is missing XML <summary> documentation."));
                }
            }

            return issues;
        }

        private static bool IsPublic(SyntaxTokenList modifiers)
            => modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword));

        private static bool HasXmlDoc(SyntaxTriviaList trivia)
            => trivia.Any(t =>
                t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));
    }
}
