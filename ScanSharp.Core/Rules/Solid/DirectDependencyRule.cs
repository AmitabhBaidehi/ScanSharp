using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Solid
{
    public class DirectDependencyRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR076";
        public override string Description => "Direct instantiation of classes instead of using dependency injection";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.High;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var suffixes = new[] { "Service", "Manager", "Repository", "Handler", "Provider" };
            var creations = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();
            foreach (var creation in creations)
            {
                var typeName = creation.Type.ToString();
                if (suffixes.Any(s => typeName.EndsWith(s)))
                {
                    var line = context.SyntaxTree.GetLineSpan(creation.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, "",
                        $"Direct instantiation of '{typeName}' — prefer dependency injection",
                        "Inject via constructor parameter using an interface"));
                }
            }

            return issues;
        }
    }
}
