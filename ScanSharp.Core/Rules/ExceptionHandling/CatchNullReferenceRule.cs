using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.ExceptionHandling
{
    public class CatchNullReferenceRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR091";
        public override string Description => "Catching NullReferenceException is a bad practice — add null checks instead";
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
                if (catchClause.Declaration != null &&
                    catchClause.Declaration.Type.ToString().Contains("NullReferenceException"))
                {
                    var line = context.SyntaxTree.GetLineSpan(catchClause.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, "",
                        "Catching NullReferenceException is a bad practice — add null checks instead",
                        "Avoid catching NullReferenceException; use null-conditional operators (?.) or explicit null checks"));
                }
            }

            return issues;
        }
    }
}
