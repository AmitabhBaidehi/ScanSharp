using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Async
{
    public class AsyncVoidRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR079";
        public override string Description => "Async void method can cause unhandled exceptions — use async Task instead";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.High;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>();
            foreach (var method in methods)
            {
                bool isAsync = method.Modifiers.Any(m => m.Kind() == SyntaxKind.AsyncKeyword);
                bool isVoid = method.ReturnType.ToString().Trim() == "void";
                if (!isAsync || !isVoid) continue;
                var name = method.Identifier.Text;
                bool isEventHandler = name.Contains("Click") || name.Contains("Changed") ||
                    name.Contains("Loaded") || name.Contains("Handler") ||
                    method.ParameterList.Parameters.Any(p => p.Type != null && 
                        p.Type.ToString().Contains("EventArgs"));
                if (!isEventHandler)
                {
                    var line = context.SyntaxTree.GetLineSpan(method.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, name,
                        $"Async void method '{name}' can cause unhandled exceptions — use async Task",
                        "Change return type to Task"));
                }
            }

            return issues;
        }
    }
}
