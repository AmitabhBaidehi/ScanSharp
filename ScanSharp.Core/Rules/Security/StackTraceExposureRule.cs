using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR029 — Avoid exposing stack traces.
    /// Detection: [ROSLYN-AST] — Finds catch blocks where Exception.StackTrace 
    /// or ToString() is passed directly to Response.Write, Page labels, or UI controls.
    /// </summary>
    public class StackTraceExposureRule : CodeReviewRuleBase
    {
        private static readonly string[] SensitiveProperties = { "StackTrace", "ToString", "Message" };

        /// <inheritdoc/>
        public override string RuleId => "CR029";

        /// <inheritdoc/>
        public override string Description => "Avoid exposing stack traces to users.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Log errors server-side and show only generic error messages to end-users.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var catches = root.DescendantNodes().OfType<CatchClauseSyntax>();

            foreach (var catchBlock in catches)
            {
                if (catchBlock.Declaration == null) continue;

                var excName = catchBlock.Declaration.Identifier.Text;
                if (string.IsNullOrEmpty(excName)) continue;

                // Check for usages of the exception variable within the block
                var uses = catchBlock.Block.DescendantNodes().OfType<MemberAccessExpressionSyntax>();

                foreach (var use in uses)
                {
                    if (use.Expression.ToString() == excName && SensitiveProperties.Contains(use.Name.ToString()))
                    {
                        // See where this is passed:
                        var parentNode = use.Parent;
                        if (parentNode != null && (IsUiOutput(parentNode) || IsInInvocation(parentNode)))
                        {
                            var line = use.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, line, 
                                description: "Exception details or stack traces are potentially exposed to page output. Critical security risk."));
                        }
                    }
                }
            }

            return issues;
        }

        private static bool IsUiOutput(SyntaxNode node)
        {
            var text = node.ToString();
            return text.Contains(".Text") || text.Contains(".InnerHtml") || text.Contains(".Value") || text.Contains("Response.Write");
        }

        private static bool IsInInvocation(SyntaxNode node)
        {
            return node.Ancestors().OfType<InvocationExpressionSyntax>().Any(inv => 
                inv.ToString().Contains("Response.Write") || 
                inv.ToString().Contains("MessageBox.Show"));
        }
    }
}
