using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Async
{
    public class UnnecessaryAsyncWrapperRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR083";
        public override string Description => "Method is an unnecessary async wrapper — returns awaited task";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.Low;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>();
            foreach (var method in methods)
            {
                bool isAsync = method.Modifiers.Any(m => m.Kind() == SyntaxKind.AsyncKeyword);
                if (!isAsync || method.Body == null) continue;
                var statements = method.Body.Statements;
                if (statements.Count == 1 && statements[0] is ReturnStatementSyntax ret
                    && ret.Expression is AwaitExpressionSyntax)
                {
                    var line = context.SyntaxTree.GetLineSpan(method.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, method.Identifier.Text,
                        $"Method '{method.Identifier.Text}' is an unnecessary async wrapper — return Task directly",
                        "Remove async/await and return the Task directly"));
                }
            }

            return issues;
        }
    }
}
