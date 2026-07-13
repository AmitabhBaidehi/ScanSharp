using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Dispose
{
    public class UsingInsteadOfTryCatchForDisposalRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR088";
        public override string Description => "Replace try/finally with .Dispose() with a using statement";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.Low;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var tryStatements = root.DescendantNodes().OfType<TryStatementSyntax>();
            foreach (var tryStmt in tryStatements)
            {
                if (tryStmt.Finally == null) continue;
                var finallyStatements = tryStmt.Finally.Block.Statements;
                if (finallyStatements.Count == 1 &&
                    finallyStatements[0] is ExpressionStatementSyntax exprStmt &&
                    exprStmt.Expression is InvocationExpressionSyntax inv &&
                    inv.Expression is MemberAccessExpressionSyntax ma &&
                    ma.Name.Identifier.Text == "Dispose")
                {
                    var line = context.SyntaxTree.GetLineSpan(tryStmt.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, "",
                        "Replace try/finally with .Dispose() with a using statement",
                        "Use 'using (var x = ...) { }' instead of manual try/finally disposal"));
                }
            }

            return issues;
        }
    }
}
