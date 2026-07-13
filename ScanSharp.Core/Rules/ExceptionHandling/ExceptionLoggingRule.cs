using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.ExceptionHandling
{
    public class ExceptionLoggingRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR092";
        public override string Description => "Excluding inner exception when rethrowing a new exception type";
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
                if (catchClause.Declaration == null || string.IsNullOrWhiteSpace(catchClause.Declaration.Identifier.Text)) continue;
                var excName = catchClause.Declaration.Identifier.Text;
                var throws = catchClause.DescendantNodes().OfType<ThrowStatementSyntax>();
                foreach (var t in throws)
                {
                    if (t.Expression is ObjectCreationExpressionSyntax creation)
                    {
                        var args = creation.ArgumentList.Arguments;
                        bool hasInner = args.Any(a => a.ToString() == excName);
                        if (!hasInner)
                        {
                            var line = context.SyntaxTree.GetLineSpan(t.Span).StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, line, "",
                                $"Excluding inner exception when rethrowing a new exception type '{creation.Type}'",
                                "Provide the original exception as the inner exception to preserve stack trace"));
                        }
                    }
                }
            }

            return issues;
        }
    }
}
