using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Naming
{
    /// <summary>
    /// CR062 — Async methods must be suffixed with "Async".
    /// Detection: [ROSLYN-AST] — finds methods with the async modifier
    /// or returning Task/Task&lt;T&gt; whose name does not end with "Async".
    /// </summary>
    public class AsyncMethodSuffixRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR062";

        /// <inheritdoc/>
        public override string Description => "Async methods must be suffixed with 'Async'.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Append 'Async' to the method name, e.g. 'GetDataAsync()'.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Naming;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                var name = method.Identifier.Text;

                // Skip if already ends with Async
                if (name.EndsWith("Async")) continue;

                bool isAsync = method.Modifiers.Any(m => m.IsKind(SyntaxKind.AsyncKeyword));
                bool returnsTask = false;

                var returnType = method.ReturnType.ToString();
                if (returnType == "Task" || returnType.StartsWith("Task<") ||
                    returnType == "ValueTask" || returnType.StartsWith("ValueTask<"))
                {
                    returnsTask = true;
                }

                if (isAsync || returnsTask)
                {
                    // Exclude Main, event handlers, and interface implementations
                    if (name == "Main") continue;
                    if (name.Contains("_")) continue; // likely event handler

                    var lineNum = method.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum,
                        methodName: name,
                        description: $"Async method '{name}' should be suffixed with 'Async' (e.g. '{name}Async')."));
                }
            }

            return issues;
        }
    }
}
