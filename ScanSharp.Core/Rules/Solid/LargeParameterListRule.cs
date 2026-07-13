using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Solid
{
    public class LargeParameterListRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR075";
        public override string Description => "Method has too many parameters — consider a parameter object";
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
                var count = method.ParameterList.Parameters.Count;
                if (count > 5)
                {
                    var line = context.SyntaxTree.GetLineSpan(method.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, method.Identifier.Text,
                        $"Method '{method.Identifier.Text}' has {count} parameters — consider a parameter object",
                        "Introduce a Parameter Object or use an options class"));
                }
            }

            return issues;
        }
    }
}
