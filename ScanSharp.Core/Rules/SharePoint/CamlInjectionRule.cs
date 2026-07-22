using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// CR101 — CAML Query Injection in SharePoint.
    /// Detects string concatenation inside CAML XML query strings assigned to SPQuery.Query.
    /// </summary>
    public class CamlInjectionRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR101";

        /// <inheritdoc/>
        public override string Description => "CAML query built via string concatenation: vulnerable to CAML injection.";

        /// <inheritdoc/>
        protected override string Recommendation => "Use parameterized CAML values or SPQuery string formatting wrappers instead of concatenating raw user strings into XML query strings.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.SharePoint;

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
            var assignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>();

            foreach (var assignment in assignments)
            {
                var leftStr = assignment.Left.ToString();
                if (leftStr.EndsWith(".Query") || leftStr == "Query")
                {
                    // Check if right side is binary addition expression containing CAML XML keywords
                    if (assignment.Right is BinaryExpressionSyntax binaryExpr && binaryExpr.IsKind(SyntaxKind.AddExpression))
                    {
                        var rightStr = assignment.Right.ToString();
                        if (rightStr.Contains("<Where>") || rightStr.Contains("<Eq>") || rightStr.Contains("<Value") || rightStr.Contains("<Contains>"))
                        {
                            var lineNum = assignment.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, lineNum, 
                                description: "CAML Query Injection risk: SPQuery.Query assigned via string concatenation with XML tags. Use parameterized values or safe string formatting."));
                        }
                    }
                    else if (assignment.Right is InterpolatedStringExpressionSyntax interpolated && interpolated.ToString().Contains("<Where>"))
                    {
                        var lineNum = assignment.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "CAML Query Injection risk: SPQuery.Query assigned via string interpolation with XML tags. Ensure interpolated values are sanitized."));
                    }
                }
            }

            return issues;
        }
    }
}
