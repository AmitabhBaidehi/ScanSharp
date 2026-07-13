using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Async
{
    public class MissingConfigureAwaitRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR080";
        public override string Description => "Missing .ConfigureAwait(false) on await — can cause deadlocks in library code";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.Low;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;
            if (!context.FilePath.Contains("Core")) return issues;

            var root = context.SyntaxTree.GetRoot();
            var awaits = root.DescendantNodes().OfType<AwaitExpressionSyntax>();
            foreach (var awaitExpr in awaits)
            {
                var inner = awaitExpr.Expression;
                bool hasConfigureAwait = inner is InvocationExpressionSyntax inv &&
                    inv.Expression is MemberAccessExpressionSyntax ma &&
                    ma.Name.Identifier.Text == "ConfigureAwait";
                if (!hasConfigureAwait)
                {
                    var line = context.SyntaxTree.GetLineSpan(awaitExpr.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, "",
                        "Missing .ConfigureAwait(false) on await — can cause deadlocks in library code",
                        "Append .ConfigureAwait(false) to the awaited expression"));
                }
            }

            return issues;
        }
    }
}
