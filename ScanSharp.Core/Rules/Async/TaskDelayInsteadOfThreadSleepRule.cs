using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Async
{
    public class TaskDelayInsteadOfThreadSleepRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR082";
        public override string Description => "Use await Task.Delay() instead of Thread.Sleep() in async context";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.Medium;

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
                if (!isAsync) continue;
                var sleepCalls = method.DescendantNodes()
                    .OfType<InvocationExpressionSyntax>()
                    .Where(inv => inv.Expression.ToString().Contains("Thread.Sleep"));
                foreach (var call in sleepCalls)
                {
                    var line = context.SyntaxTree.GetLineSpan(call.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, method.Identifier.Text,
                        "Use 'await Task.Delay()' instead of 'Thread.Sleep()' in async context",
                        "Replace Thread.Sleep(ms) with await Task.Delay(ms)"));
                }
            }

            return issues;
        }
    }
}
