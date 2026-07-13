using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR033 — Use Caching for Expensive Operations.
    /// Detection: [ROSLYN-AST] — Finds complex or slow method names (e.g. Fetch, GetDetails, Calculate)
    /// without references to Cache["key"], HttpContext.Current.Cache, or MemoryCache.
    /// </summary>
    public class MissingCacheRule : CodeReviewRuleBase
    {
        private static readonly string[] CachingKeywords = { "Cache", "MemoryCache", "Session", "Redis" };
        private static readonly string[] ExpensiveKeywords = { "Fetch", "GetAll", "Report", "Calculate", "LoadAll" };

        /// <inheritdoc/>
        public override string RuleId => "CR033";

        /// <inheritdoc/>
        public override string Description => "Use Caching for expensive operations.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Wrap long-running data fetches or calculations in a caching layer (HttpContext.Cache).";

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
                var name = method.Identifier.Text;
                if (ExpensiveKeywords.Any(k => name.Contains(k)))
                {
                    if (method.Body != null && !HasCachingInBody(method.Body))
                    {
                        var lineNum = method.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            methodName: name, 
                            description: $"Method '{name}' likely performs expensive operations but doesn't seem to use caching."));
                    }
                }
            }

            return issues;
        }

        private static bool HasCachingInBody(SyntaxNode body)
        {
            var text = body.ToString();
            return CachingKeywords.Any(k => text.Contains(k));
        }
    }
}
