using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Async
{
    public class BlockingAsyncCallRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR081";
        public override string Description => "Blocking call on async Task can cause deadlocks — use await instead";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.High;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var memberAccesses = root.DescendantNodes().OfType<MemberAccessExpressionSyntax>();
            foreach (var ma in memberAccesses)
            {
                var name = ma.Name.Identifier.Text;
                if (name == "Result" || name == "Wait")
                {
                    var line = context.SyntaxTree.GetLineSpan(ma.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, "",
                        $"Blocking call '.{name}' on async Task can cause deadlocks — use await",
                        "Replace with await to avoid thread pool starvation"));
                }
            }

            return issues;
        }
    }
}
