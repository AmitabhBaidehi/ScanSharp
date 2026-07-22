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
    /// CR102 — Unbounded SPQuery Execution.
    /// Flags SPQuery constructed without an explicit RowLimit property set.
    /// </summary>
    public class UnboundedSpQueryRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR102";

        /// <inheritdoc/>
        public override string Description => "SPQuery constructed without an explicit RowLimit property set: risks unbounded list query execution.";

        /// <inheritdoc/>
        protected override string Recommendation => "Always set query.RowLimit = <uint> on SPQuery instances to prevent unbounded list scans and List View Threshold errors.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.SharePoint;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var objectCreations = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();

            foreach (var creation in objectCreations)
            {
                var typeStr = creation.Type.ToString();
                if (typeStr == "SPQuery" || typeStr.EndsWith(".SPQuery"))
                {
                    // Check enclosing method body for RowLimit assignment
                    var method = creation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    if (method != null)
                    {
                        var methodBodyStr = method.Body?.ToString() ?? method.ExpressionBody?.ToString() ?? "";
                        if (!methodBodyStr.Contains("RowLimit"))
                        {
                            var lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, lineNum, 
                                description: "Unbounded SPQuery risk: SPQuery created without setting RowLimit property. Set RowLimit to prevent threshold exceptions."));
                        }
                    }
                }
            }

            return issues;
        }
    }
}
