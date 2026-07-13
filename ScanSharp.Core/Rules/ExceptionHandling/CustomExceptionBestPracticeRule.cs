using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.ExceptionHandling
{
    public class CustomExceptionBestPracticeRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR093";
        public override string Description => "Custom exception missing standard constructors";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.Medium;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var classes = root.DescendantNodes().OfType<ClassDeclarationSyntax>();
            foreach (var cls in classes)
            {
                if (!cls.Identifier.Text.EndsWith("Exception")) continue;
                bool isException = cls.BaseList != null &&
                    cls.BaseList.Types.Any(t => t.Type.ToString().Contains("Exception"));
                if (!isException) continue;
                var ctors = cls.DescendantNodes().OfType<ConstructorDeclarationSyntax>();
                bool hasDefault = ctors.Any(c => c.ParameterList.Parameters.Count == 0);
                bool hasMsg = ctors.Any(c => c.ParameterList.Parameters.Count == 1 &&
                    c.ParameterList.Parameters[0].Type.ToString() == "string");
                bool hasInner = ctors.Any(c => c.ParameterList.Parameters.Count == 2 &&
                    c.ParameterList.Parameters[1].Type.ToString().Contains("Exception"));
                if (!hasDefault || !hasMsg || !hasInner)
                {
                    var line = context.SyntaxTree.GetLineSpan(cls.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, cls.Identifier.Text,
                        "Custom exception missing standard constructors (default, string, string+Exception)",
                        "Implement all 3 standard exception constructors"));
                }
            }

            return issues;
        }
    }
}
