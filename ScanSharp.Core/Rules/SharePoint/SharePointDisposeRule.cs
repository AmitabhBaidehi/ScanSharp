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
    /// CR041 — Dispose SPWeb and SPSite objects.
    /// Detection: [ROSLYN-AST] — Finds creations of SPSite/SPWeb and checks
    /// if they're wrapped in 'using' or if there's a corresponding .Dispose() call.
    /// </summary>
    public class SharePointDisposeRule : CodeReviewRuleBase
    {
        private static readonly string[] SharePointDisposables = { "SPSite", "SPWeb" };

        /// <inheritdoc/>
        public override string RuleId => "CR041";

        /// <inheritdoc/>
        public override string Description => "Dispose SPSite and SPWeb objects correctly.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Wrap SPSite and SPWeb objects in 'using' blocks or manually call .Dispose() to prevent memory leaks.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.SharePoint;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.CSharp && IsCodeBehindFile(fileType); // Simplified logic

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var creations = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();

            foreach (var creation in creations)
            {
                var type = creation.Type.ToString();
                if (SharePointDisposables.Any(d => type.Contains(d)))
                {
                    // Check if parent is a 'Using' statement
                    bool isInsideUsing = creation.Ancestors().OfType<UsingStatementSyntax>().Any();
                    
                    // Check for manual Dispose() call in the same method
                    var method = creation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    bool hasManualDispose = method?.Body?
                        .DescendantNodes().OfType<InvocationExpressionSyntax>()
                        .Any(inv => inv.ToString().Contains(".Dispose()")) ?? false;

                    if (!isInsideUsing && !hasManualDispose)
                    {
                        var lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: $"SharePoint object '{type}' created without 'using' or 'Dispose()'. Memory leak risk."));
                    }
                }
            }

            return issues;
        }

    }
}
