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
    /// CR067 — Avoid using 'this.' qualifier unless required for disambiguation.
    /// Detection: [ROSLYN-AST] — finds MemberAccessExpressionSyntax where the
    /// expression is ThisExpressionSyntax and it is not in a constructor or
    /// method with a parameter of the same name.
    /// </summary>
    public class AvoidThisQualifierRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR067";

        /// <inheritdoc/>
        public override string Description => "Avoid unnecessary 'this.' qualifier.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Remove 'this.' prefix unless needed for disambiguation with a parameter or local of the same name.";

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

            foreach (var memberAccess in root.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                // Only care about this.X
                if (!(memberAccess.Expression is ThisExpressionSyntax)) continue;

                var memberName = memberAccess.Name.Identifier.Text;

                // Check if there's a parameter or local with the same name
                // in the enclosing method/constructor — if so, 'this.' is required
                var enclosingMethod = memberAccess.Ancestors()
                    .OfType<BaseMethodDeclarationSyntax>().FirstOrDefault();

                if (enclosingMethod != null)
                {
                    var paramNames = enclosingMethod.ParameterList.Parameters
                        .Select(p => p.Identifier.Text).ToList();

                    if (paramNames.Contains(memberName))
                        continue; // 'this.' needed for disambiguation
                }

                var lineNum = memberAccess.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                issues.Add(CreateIssue(context, lineNum,
                    description: $"Unnecessary 'this.{memberName}' — remove 'this.' qualifier unless needed for disambiguation."));
            }

            return issues;
        }
    }
}
