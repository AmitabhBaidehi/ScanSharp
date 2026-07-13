using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.CodeQuality
{
    /// <summary>
    /// CR068 — String interpolation preferred over string.Format() or concatenation.
    /// Detection: [ROSLYN-AST] — finds invocations of string.Format() and flags them.
    /// </summary>
    public class PreferStringInterpolationRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR068";

        /// <inheritdoc/>
        public override string Description => "Prefer string interpolation over string.Format().";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Replace string.Format(\"...\", args) with $\"...{args}\" for readability.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.CodeQuality;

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

            foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var expr = invocation.Expression.ToString();

                // Check for string.Format(...) or String.Format(...)
                if (expr == "string.Format" || expr == "String.Format")
                {
                    var lineNum = invocation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

                    // Get the enclosing method name for context
                    var method = invocation.Ancestors()
                        .OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    var methodName = method?.Identifier.Text;

                    issues.Add(CreateIssue(context, lineNum,
                        methodName: methodName,
                        description: "Use string interpolation ($\"...\") instead of string.Format() for better readability."));
                }
            }

            return issues;
        }
    }
}
