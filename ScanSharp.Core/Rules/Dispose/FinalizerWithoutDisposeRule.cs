using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Dispose
{
    public class FinalizerWithoutDisposeRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR087";
        public override string Description => "Class has finalizer but doesn't implement IDisposable";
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
                bool hasFinalizer = cls.DescendantNodes()
                    .OfType<DestructorDeclarationSyntax>().Any();
                if (!hasFinalizer) continue;
                bool hasDispose = cls.DescendantNodes()
                    .OfType<MethodDeclarationSyntax>()
                    .Any(m => m.Identifier.Text == "Dispose");
                if (!hasDispose)
                {
                    var line = context.SyntaxTree.GetLineSpan(cls.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, cls.Identifier.Text,
                        $"Class '{cls.Identifier.Text}' has finalizer but no Dispose() — implement IDisposable",
                        "Implement the full IDisposable pattern with Dispose(bool disposing)"));
                }
            }

            return issues;
        }
    }
}
