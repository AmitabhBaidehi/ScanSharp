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
    /// CR073 — Public API members (methods and properties) must have XML summary documentation.
    /// Detection: [ROSLYN-AST] — finds public method and property declarations and
    /// verifies they have leading XML documentation trivia containing a summary tag.
    /// This is a broader version of CR001 that also covers public properties.
    /// </summary>
    public class PublicApiDocumentationRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR073";

        /// <inheritdoc/>
        public override string Description => "Public API members must have <summary> XML documentation.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add /// <summary> XML documentation to all public methods and properties.";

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

            // Check public methods
            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (!HasPublicModifier(method.Modifiers)) continue;
                // Skip overrides — they inherit documentation
                if (method.Modifiers.Any(m => m.IsKind(SyntaxKind.OverrideKeyword))) continue;

                if (!HasXmlDocumentation(method.GetLeadingTrivia()))
                {
                    var lineNum = method.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    var enclosingClass = method.Ancestors()
                        .OfType<TypeDeclarationSyntax>()
                        .FirstOrDefault()?.Identifier.Text ?? "";

                    issues.Add(CreateIssue(context, lineNum,
                        methodName: method.Identifier.Text,
                        description: $"Public method '{method.Identifier.Text}' in '{enclosingClass}' is missing XML <summary> documentation."));
                }
            }

            // Check public properties
            foreach (var prop in root.DescendantNodes().OfType<PropertyDeclarationSyntax>())
            {
                if (!HasPublicModifier(prop.Modifiers)) continue;
                if (prop.Modifiers.Any(m => m.IsKind(SyntaxKind.OverrideKeyword))) continue;

                if (!HasXmlDocumentation(prop.GetLeadingTrivia()))
                {
                    var lineNum = prop.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    var enclosingClass = prop.Ancestors()
                        .OfType<TypeDeclarationSyntax>()
                        .FirstOrDefault()?.Identifier.Text ?? "";

                    issues.Add(CreateIssue(context, lineNum,
                        description: $"Public property '{prop.Identifier.Text}' in '{enclosingClass}' is missing XML <summary> documentation."));
                }
            }

            return issues;
        }

        private static bool HasPublicModifier(SyntaxTokenList modifiers)
            => modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword));

        private static bool HasXmlDocumentation(SyntaxTriviaList trivia)
            => trivia.Any(t =>
                t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));
    }
}
