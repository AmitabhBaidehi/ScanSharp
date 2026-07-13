using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.ExceptionHandling
{
    public class ExceptionInFinallyRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR090";
        public override string Description => "Throwing exception in finally block will swallow the original exception";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.High;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var finallyBlocks = root.DescendantNodes().OfType<FinallyClauseSyntax>();
            foreach (var fin in finallyBlocks)
            {
                var throws = fin.DescendantNodes().OfType<ThrowStatementSyntax>();
                foreach (var t in throws)
                {
                    var line = context.SyntaxTree.GetLineSpan(t.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, "",
                        "Throwing exception in finally block will swallow the original exception",
                        "Never throw from finally blocks"));
                }
            }

            return issues;
        }
    }
}
