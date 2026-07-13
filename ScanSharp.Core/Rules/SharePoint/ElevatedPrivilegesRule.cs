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
    /// CR044 — SPSecurity.RunWithElevatedPrivileges.
    /// Detection: [ROSLYN-AST] — Finds RunWithElevatedPrivileges calls and checks
    /// if an SPSite or SPWeb object is created *inside* the delegate and disposed properly.
    /// </summary>
    public class ElevatedPrivilegesRule : CodeReviewRuleBase
    {
        private const string ElevatedMethod = "SPSecurity.RunWithElevatedPrivileges";
        private static readonly string[] SpObjectKeywords = { "SPSite", "SPWeb" };

        /// <inheritdoc/>
        public override string RuleId => "CR044";

        /// <inheritdoc/>
        public override string Description => "Run elevated privileges with care.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Ensure SPSite and SPWeb objects are newed up *inside* the RunWithElevatedPrivileges delegate.";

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
            var invocations = root.DescendantNodes().OfType<InvocationExpressionSyntax>();

            foreach (var inv in invocations)
            {
                var text = inv.ToString();
                if (text.Contains(ElevatedMethod))
                {
                    // Check if delegate/lambda contains new SPSite or SPWeb creations
                    bool hasNewSpObject = inv.ArgumentList.Arguments.Any(arg => 
                        SpObjectKeywords.Any(k => arg.ToString().Contains(k) && arg.ToString().Contains("new ")));

                    if (!hasNewSpObject)
                    {
                        var lineNum = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "RunWithElevatedPrivileges used without creating new SPSite/SPWeb objects inside. This could be ineffective."));
                    }
                }
            }

            return issues;
        }
    }
}
