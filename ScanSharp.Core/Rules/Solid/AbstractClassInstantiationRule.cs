using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Solid
{
    public class AbstractClassInstantiationRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR078";
        public override string Description => "Class inherits from a base class but does not override any members — potential LSP violation";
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
                if (cls.BaseList == null || cls.BaseList.Types.Count == 0) continue;
                var hasBase = cls.BaseList.Types.Any(t => {
                    var name = t.Type.ToString();
                    return !name.StartsWith("I") || name.Length < 2 || !char.IsUpper(name[1]);
                });
                if (!hasBase) continue;
                var overrideCount = cls.DescendantNodes()
                    .OfType<MethodDeclarationSyntax>()
                    .Count(m => m.Modifiers.Any(mod => mod.Kind() == SyntaxKind.OverrideKeyword));
                if (overrideCount == 0)
                {
                    var line = context.SyntaxTree.GetLineSpan(cls.Span).StartLinePosition.Line + 1;
                    var baseName = cls.BaseList.Types.First().Type.ToString();
                    issues.Add(CreateIssue(context, line, cls.Identifier.Text,
                        $"Class '{cls.Identifier.Text}' inherits '{baseName}' but overrides nothing — may violate LSP",
                        "Override at least one base member or reconsider the inheritance hierarchy"));
                }
            }

            return issues;
        }
    }
}
