using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Dispose
{
    public class DisposePatternRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR086";
        public override string Description => "Class implements IDisposable but missing bool _disposed guard";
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
                bool implementsDisposable = cls.BaseList != null &&
                    cls.BaseList.Types.Any(t => t.Type.ToString() == "IDisposable");
                if (!implementsDisposable) continue;
                bool hasDisposeMethod = cls.DescendantNodes()
                    .OfType<MethodDeclarationSyntax>()
                    .Any(m => m.Identifier.Text == "Dispose");
                bool hasDisposedFlag = cls.DescendantNodes()
                    .OfType<FieldDeclarationSyntax>()
                    .Any(f => f.Declaration.Variables.Any(v =>
                        v.Identifier.Text == "_disposed" || v.Identifier.Text == "disposed"));
                if (hasDisposeMethod && !hasDisposedFlag)
                {
                    var line = context.SyntaxTree.GetLineSpan(cls.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, cls.Identifier.Text,
                        $"Class '{cls.Identifier.Text}' implements IDisposable but missing bool _disposed guard",
                        "Add a 'private bool _disposed;' field and guard Dispose() with it"));
                }
            }

            return issues;
        }
    }
}
