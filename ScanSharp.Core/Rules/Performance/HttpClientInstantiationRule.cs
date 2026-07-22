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
    /// Flags HttpClient instantiated inside methods or using statements (causes socket exhaustion in .NET Framework 4.8).
    /// </summary>
    public class HttpClientInstantiationRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR103";

        /// <inheritdoc/>
        public override string Description => "HttpClient instantiated inside method or using statement: causes socket exhaustion under load in .NET Framework 4.8.";

        /// <inheritdoc/>
        protected override string Recommendation => "Declare a static or singleton HttpClient instance (e.g. 'private static readonly HttpClient _client = new HttpClient();') and reuse it across requests.";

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
                    // Check if instantiated inside a method (local variable or using block) rather than a static/field initializer
                    var enclosingMethod = creation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    if (enclosingMethod != null)
                    {
                        var lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "HttpClient socket exhaustion risk: HttpClient instantiated inside a method or using block. Reuse a static/singleton HttpClient instance (e.g., 'private static readonly HttpClient _client = new HttpClient();')."));
                    }
                }
            }

            return issues;
        }
    }
}
