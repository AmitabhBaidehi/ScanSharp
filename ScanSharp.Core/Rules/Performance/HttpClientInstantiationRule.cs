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
    /// CR103 — HttpClient Instantiation Anti-Pattern.
    /// Flags HttpClient instantiated per-request or inside using statements (causes socket exhaustion).
    /// </summary>
    public class HttpClientInstantiationRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR103";

        /// <inheritdoc/>
        public override string Description => "HttpClient instantiated per-request or in using statement: causes socket exhaustion (use IHttpClientFactory or singleton).";

        /// <inheritdoc/>
        protected override string Recommendation => "Reuse HttpClient instances via static/singleton lifetime or use IHttpClientFactory to prevent socket exhaustion under high load.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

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
            var objectCreations = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();

            foreach (var creation in objectCreations)
            {
                var typeStr = creation.Type.ToString();
                if (typeStr == "HttpClient" || typeStr.EndsWith(".HttpClient"))
                {
                    // Check if instantiated inside a method (local variable or using block) rather than a field initializer
                    var enclosingMethod = creation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    if (enclosingMethod != null)
                    {
                        var lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "HttpClient instantiation inside method: instantiating HttpClient per-request or in using blocks causes socket exhaustion. Reuse a single instance or use IHttpClientFactory."));
                    }
                }
            }

            return issues;
        }
    }
}
