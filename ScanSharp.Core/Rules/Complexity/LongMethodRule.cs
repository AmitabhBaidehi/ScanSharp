using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Complexity
{
    /// <summary>
    /// CR019 — Methods must not exceed 50 lines.
    /// Detection: [ROSLYN-AST] — Calculates line count (OpenBrace to CloseBrace)
    /// for each method declaration.
    /// </summary>
    public class LongMethodRule : CodeReviewRuleBase
    {
        private const int MaxLineCount = 50;

        /// <inheritdoc/>
        public override string RuleId => "CR019";

        /// <inheritdoc/>
        public override string Description => $"Methods must not exceed {MaxLineCount} lines.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            $"Refactor long methods by extracting logical sections into smaller, focused helper methods.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Complexity;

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
                if (method.Body == null) continue;

                var lineSpan = method.Body.GetLocation().GetLineSpan();
                var lineCount = lineSpan.EndLinePosition.Line - lineSpan.StartLinePosition.Line;

                if (lineCount > MaxLineCount)
                {
                    var startLine = lineSpan.StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, startLine, 
                        methodName: method.Identifier.Text,
                        description: $"Method '{method.Identifier.Text}' is too long ({lineCount} lines)."));
                }
            }

            return issues;
        }
    }
}
