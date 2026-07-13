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
    /// CR005 — Interfaces must contain XML summary comments.
    /// Detection: [ROSLYN-AST] — finds all InterfaceDeclarationSyntax nodes and
    /// checks leading trivia for an XML documentation comment.
    /// </summary>
    public class MissingInterfaceSummaryRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR005";

        /// <inheritdoc/>
        public override string Description => "Interfaces must contain XML summary comments.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add /// <summary> XML documentation above every interface declaration.";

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

            foreach (var iface in context.SyntaxTree.GetRoot()
                                          .DescendantNodes()
                                          .OfType<InterfaceDeclarationSyntax>())
            {
                if (!HasXmlDoc(iface.GetLeadingTrivia()))
                {
                    var line = iface.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line,
                        description: $"Interface '{iface.Identifier.Text}' is missing XML <summary> documentation."));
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
