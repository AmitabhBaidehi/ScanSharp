using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.ExceptionHandling
{
    public class SwallowedExceptionRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR089";
        public override string Description => "Exception silently swallowed in catch block — add logging or rethrow";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.High;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var catches = root.DescendantNodes().OfType<CatchClauseSyntax>();
            foreach (var catchClause in catches)
            {
                var stmts = catchClause.Block.Statements;
                if (stmts.Count == 0) continue; // EmptyCatchBlockRule handles empty
                bool hasMethodCall = stmts.OfType<ExpressionStatementSyntax>()
                    .Any(s => s.Expression is InvocationExpressionSyntax);
                bool hasThrow = stmts.OfType<ThrowStatementSyntax>().Any();
                if (!hasMethodCall && !hasThrow)
                {
                    var line = context.SyntaxTree.GetLineSpan(catchClause.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, "",
                        "Exception silently swallowed in catch block — add logging or rethrow",
                        "Log the exception or rethrow it"));
                }
            }

            return issues;
        }
    }
}
