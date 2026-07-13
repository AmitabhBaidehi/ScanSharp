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
    /// CR003 — Non-void public methods must include a &lt;returns&gt; documentation tag.
    /// Detection: [ROSLYN-AST] — finds public methods whose return type is not void
    /// and verifies that the XML doc trivia contains a &lt;returns&gt; element.
    /// </summary>
    public class MissingReturnsDocRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR003";

        /// <inheritdoc/>
        public override string Description =>
            "Non-void public methods must include a <returns> documentation tag.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add /// <returns> to describe what the method returns and its meaning.";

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

            var root = context.SyntaxTree.GetRoot();

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (!IsPublic(method.Modifiers)) continue;
                if (IsVoidReturn(method.ReturnType)) continue;

                var triviaText = GetDocumentationText(method.GetLeadingTrivia());
                if (!triviaText.Contains("<returns"))
                {
                    var lineNumber = method.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(
                        context,
                        lineNumber,
                        methodName: method.Identifier.Text,
                        description: $"Public method '{method.Identifier.Text}' returns '{method.ReturnType}' but is missing <returns> documentation."));
                }
            }

            return issues;
        }

        private static bool IsPublic(SyntaxTokenList modifiers)
            => modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword));

        private static bool IsVoidReturn(TypeSyntax returnType)
            => returnType is PredefinedTypeSyntax pts &&
               pts.Keyword.IsKind(SyntaxKind.VoidKeyword);

        private static string GetDocumentationText(SyntaxTriviaList trivia)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var t in trivia)
            {
                if (t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                    t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                    sb.Append(t.ToFullString());
            }
            return sb.ToString();
        }
    }
}
