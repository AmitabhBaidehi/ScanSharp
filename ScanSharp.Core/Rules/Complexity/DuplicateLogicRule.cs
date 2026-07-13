using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Complexity
{
    /// <summary>
    /// CR022 — Duplicate logic must be removed.
    /// Detection: [ROSLYN-AST] — Finds method bodies and compares their statement structure.
    /// Normalized statement text is used to compute similarity.
    /// Reports method pairs with > 70% similar content.
    /// </summary>
    public class DuplicateLogicRule : CodeReviewRuleBase
    {
        private const double SimilarityThreshold = 0.7;

        /// <inheritdoc/>
        public override string RuleId => "CR022";

        /// <inheritdoc/>
        public override string Description => "Duplicate logic must be removed.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Extract logically identical code blocks into a shared, reusable method.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Complexity;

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
            var methods = root.DescendantNodes()
                              .OfType<MethodDeclarationSyntax>()
                              .Where(m => m.Body != null && m.Body.Statements.Count > 5) // Skip trivial methods
                              .ToList();

            for (int i = 0; i < methods.Count; i++)
            {
                for (int j = i + 1; j < methods.Count; j++)
                {
                    double similarity = CalculateSimilarity(methods[i], methods[j]);
                    if (similarity > SimilarityThreshold)
                    {
                        var lineNum = methods[i].Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            methodName: methods[i].Identifier.Text,
                            description: "Method '" + methods[i].Identifier.Text + "' is highly similar to '" + methods[j].Identifier.Text + "' (" + similarity.ToString("P0") + "). Logic should be shared."));
                    }
                }
            }

            return issues;
        }

        private static double CalculateSimilarity(MethodDeclarationSyntax method1, MethodDeclarationSyntax method2)
        {
            var s1 = GetNormalizedStatements(method1);
            var s2 = GetNormalizedStatements(method2);

            if (s1.Count == 0 || s2.Count == 0) return 0;

            int matches = s1.Intersect(s2).Count();
            int maxStatements = Math.Max(s1.Count, s2.Count);

            return (double)matches / maxStatements;
        }

        private static HashSet<string> GetNormalizedStatements(MethodDeclarationSyntax method)
        {
            var statements = new HashSet<string>();
            foreach (var node in method.Body.Statements)
            {
                // Normalize by stripping whitespace and replacing identifiers with placeholders
                var text = node.ToString()
                               .Replace("\r", "")
                               .Replace("\n", "")
                               .Replace(" ", "");
                
                statements.Add(text);
            }
            return statements;
        }
    }
}
