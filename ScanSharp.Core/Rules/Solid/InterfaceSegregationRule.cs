using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Solid
{
    public class InterfaceSegregationRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR077";
        public override string Description => "Interface has too many methods — violates Interface Segregation Principle";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.Medium;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var interfaces = root.DescendantNodes().OfType<InterfaceDeclarationSyntax>();
            foreach (var iface in interfaces)
            {
                var count = iface.DescendantNodes().OfType<MethodDeclarationSyntax>().Count();
                if (count > 10)
                {
                    var line = context.SyntaxTree.GetLineSpan(iface.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, iface.Identifier.Text,
                        $"Interface '{iface.Identifier.Text}' has {count} methods — consider splitting",
                        "Apply Interface Segregation Principle — split into focused interfaces"));
                }
            }

            return issues;
        }
    }
}
