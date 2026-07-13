using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Naming
{
    /// <summary>
    /// CR015 — Methods must use PascalCase.
    /// Detection: [ROSLYN-AST] — Checks all method declarations match PascalCase.
    /// </summary>
    public class PascalCaseMethodRule : CodeReviewRuleBase
    {
        private static readonly Regex PascalCaseRegex = new Regex(@"^[A-Z][a-zA-Z0-9]*$", RegexOptions.Compiled);

        /// <inheritdoc/>
        public override string RuleId => "CR015";

        /// <inheritdoc/>
        public override string Description => "Methods must use PascalCase.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Rename methods to start with an uppercase letter and use PascalCase (e.g. GetInvestigation).";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Naming;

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

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                var name = method.Identifier.Text;
                if (!PascalCaseRegex.IsMatch(name))
                {
                    var lineNum = method.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        methodName: name,
                        description: $"Method '{name}' should use PascalCase naming."));
                }
            }

            return issues;
        }
    }
}
