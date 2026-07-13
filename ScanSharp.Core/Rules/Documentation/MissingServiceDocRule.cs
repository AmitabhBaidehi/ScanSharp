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
    /// CR007 — Service and Repository classes must contain documentation.
    /// Detection: [ROSLYN-AST] — finds all ClassDeclarationSyntax whose name ends
    /// with "Service" or "Repository" and checks for an XML summary comment.
    /// </summary>
    public class MissingServiceDocRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR007";

        /// <inheritdoc/>
        public override string Description =>
            "Service and Repository classes must contain XML documentation.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add /// <summary> documentation to all classes ending in 'Service' or 'Repository'.";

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

            foreach (var cls in context.SyntaxTree.GetRoot()
                                        .DescendantNodes()
                                        .OfType<ClassDeclarationSyntax>())
            {
                var name = cls.Identifier.Text;
                if (!name.EndsWith("Service") && !name.EndsWith("Repository"))
                    continue;

                if (!HasXmlDoc(cls.GetLeadingTrivia()))
                {
                    var line = cls.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line,
                        description: $"Service/Repository class '{name}' is missing XML <summary> documentation."));
                }
            }

            return issues;
        }

        private static bool HasXmlDoc(SyntaxTriviaList trivia)
            => trivia.Any(t =>
                t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));
    }
}
