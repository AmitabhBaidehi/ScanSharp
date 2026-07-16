using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR096 — Detects repeated expensive method calls in the same method body without caching.
    /// </summary>
    public class RepeatedExpensiveCallsRule : CodeReviewRuleBase
    {
        private static readonly string[] CacheKeywords = { "Cache", "MemoryCache", "Session", "Dictionary" };
        private static readonly string[] ExpensivePrefixes = { "Fetch", "Get", "Load", "Query", "Retrieve", "Calculate" };

        /// <inheritdoc/>
        public override string RuleId => "CR096";

        /// <inheritdoc/>
        public override string Description => "Repeated expensive method calls with identical parameters in the same method body without caching";

        /// <inheritdoc/>
        protected override string Recommendation => "Cache the results of expensive operations in a local variable, memory cache, or dictionary.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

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
            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>();

            foreach (var method in methods)
            {
                if (method.Body == null) continue;

                var bodyText = method.Body.ToString();
                if (CacheKeywords.Any(k => bodyText.Contains(k))) continue;

                var invocations = method.Body.DescendantNodes().OfType<InvocationExpressionSyntax>();
                var callCounts = new Dictionary<string, List<InvocationExpressionSyntax>>();

                foreach (var inv in invocations)
                {
                    var nameText = inv.Expression.ToString();
                    if (!ExpensivePrefixes.Any(p => nameText.Contains(p))) continue;

                    var normalizedText = inv.ToString().Replace(" ", "").Replace("\r", "").Replace("\n", "");
                    if (!callCounts.ContainsKey(normalizedText))
                    {
                        callCounts[normalizedText] = new List<InvocationExpressionSyntax>();
                    }
                    callCounts[normalizedText].Add(inv);
                }

                foreach (var kvp in callCounts)
                {
                    if (kvp.Value.Count >= 2)
                    {
                        var firstInv = kvp.Value[0];
                        var lineNum = firstInv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, description: $"Expensive call '{kvp.Value[0].Expression}' called repeatedly with identical parameters. Store result in a variable or cache it."));
                    }
                }
            }

            return issues;
        }
    }
}
