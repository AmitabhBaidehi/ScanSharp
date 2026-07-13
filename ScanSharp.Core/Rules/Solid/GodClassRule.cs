using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Solid
{
    public class GodClassRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR074";
        public override string Description => "Class has too many methods — violates Single Responsibility Principle";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.High;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var classes = root.DescendantNodes().OfType<ClassDeclarationSyntax>();
            foreach (var cls in classes)
            {
                var methodCount = cls.DescendantNodes()
                    .OfType<MethodDeclarationSyntax>().Count();
                if (methodCount > 20)
                {
                    var line = context.SyntaxTree.GetLineSpan(cls.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, cls.Identifier.Text,
                        $"Class '{cls.Identifier.Text}' has {methodCount} methods — violates Single Responsibility",
                        "Split into smaller focused classes"));
                }
            }

            return issues;
        }
    }
}
