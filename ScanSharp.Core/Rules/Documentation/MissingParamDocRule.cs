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
    /// CR002 — Public method parameters must be documented with &lt;param&gt; tags.
    /// Detection: [ROSLYN-AST] — for each public method with parameters, checks
    /// that every parameter name appears in a &lt;param name="..."&gt; tag in the XML doc.
    /// </summary>
    public class MissingParamDocRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR002";

        /// <inheritdoc/>
        public override string Description =>
            "Public method parameters must be documented with <param> tags.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add /// <param name=\"paramName\"> for each parameter in the XML documentation block.";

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
                if (!method.ParameterList.Parameters.Any()) continue;

                var triviaText  = GetDocumentationText(method.GetLeadingTrivia());
                var lineNumber  = method.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

                foreach (var param in method.ParameterList.Parameters)
                {
                    var paramName = param.Identifier.Text;
                    if (!triviaText.Contains($"<param name=\"{paramName}\"") &&
                        !triviaText.Contains($"<param name='{paramName}'"))
                    {
                        issues.Add(CreateIssue(
                            context,
                            lineNumber,
                            methodName: method.Identifier.Text,
                            description: $"Parameter '{paramName}' in method '{method.Identifier.Text}' is missing <param> documentation."));
                    }
                }
            }

            return issues;
        }

        private static bool IsPublic(SyntaxTokenList modifiers)
            => modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword));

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
