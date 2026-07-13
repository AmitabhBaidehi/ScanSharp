using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.CodeQuality
{
    /// <summary>
    /// CR070 — Do not use 'throw ex' — use 'throw' to preserve stack trace.
    /// Detection: [ROSLYN-AST] — finds throw statements inside catch blocks where
    /// the thrown expression is the caught exception variable.
    /// </summary>
    public class ThrowExRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR070";

        /// <inheritdoc/>
        public override string Description => "Do not use 'throw ex' — use 'throw' to preserve stack trace.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Replace 'throw ex;' with 'throw;' to preserve the original stack trace. Using 'throw ex;' resets the stack trace.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.CodeQuality;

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
                if (catchClause.Declaration == null) continue;

                var exceptionVarName = catchClause.Declaration.Identifier.Text;
                if (string.IsNullOrEmpty(exceptionVarName)) continue;

                // Find throw statements in this catch block
                foreach (var throwStmt in catchClause.Block.DescendantNodes().OfType<ThrowStatementSyntax>())
                {
                    // 'throw;' has no expression — that's correct
                    if (throwStmt.Expression == null) continue;

                    // 'throw ex;' — expression is the exception variable
                    if (throwStmt.Expression is IdentifierNameSyntax id &&
                        id.Identifier.Text == exceptionVarName)
                    {
                        var lineNum = throwStmt.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum,
                            description: $"'throw {exceptionVarName};' resets the stack trace. Use 'throw;' instead to preserve the original stack trace."));
                    }
                }
            }

            return issues;
        }
    }
}
