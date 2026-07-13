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
    /// CR012 — Empty catch blocks are not allowed.
    /// Detection: [ROSLYN-AST] — Identifies catch blocks with zero statements
    /// and no comments inside explaining why it's empty.
    /// </summary>
    public class EmptyCatchBlockRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR012";

        /// <inheritdoc/>
        public override string Description => "Empty catch blocks are not allowed.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Either handle the exception correctly, log it, or rethrow. Never silently swallow errors.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.DeadCode;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            foreach (var catchClause in root.DescendantNodes().OfType<CatchClauseSyntax>())
            {
                if (catchClause.Block.Statements.Count == 0 && !HasComment(catchClause.Block))
                {
                    var lineNum = catchClause.CatchKeyword.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, description: "Empty catch block detected. This silently swallows errors and makes debugging difficult."));
                }
            }

            return issues;
        }

        private static bool HasComment(BlockSyntax block)
        {
            return block.DescendantTrivia().Any(t =>
                t.IsKind(SyntaxKind.SingleLineCommentTrivia) ||
                t.IsKind(SyntaxKind.MultiLineCommentTrivia));
        }
    }
}
