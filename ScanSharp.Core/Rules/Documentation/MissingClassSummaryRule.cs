using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ScanSharp.Core.Rules.Documentation
{
    /// <summary>
    /// CR004 — Classes must contain XML summary comments.
    /// Detection: [ROSLYN-AST] — finds all ClassDeclarationSyntax nodes and checks
    /// the leading trivia for an XML documentation comment.
    /// </summary>
    public class MissingClassSummaryRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR004";

        /// <inheritdoc/>
        public override string Description => "Classes must contain XML summary comments.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add /// <summary> XML documentation above every class declaration.";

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
                if (!HasXmlDoc(cls.GetLeadingTrivia()))
                {
                    var line = cls.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line,
                        description: $"Class '{cls.Identifier.Text}' is missing XML <summary> documentation."));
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
