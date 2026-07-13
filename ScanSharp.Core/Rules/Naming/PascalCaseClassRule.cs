using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Naming
{
    /// <summary>
    /// CR016 — Classes must use PascalCase.
    /// Detection: [ROSLYN-AST] — Checks all class declarations match PascalCase.
    /// </summary>
    public class PascalCaseClassRule : CodeReviewRuleBase
    {
        private static readonly Regex PascalCaseRegex = new Regex(@"^[A-Z][a-zA-Z0-9]*$", RegexOptions.Compiled);

        /// <inheritdoc/>
        public override string RuleId => "CR016";

        /// <inheritdoc/>
        public override string Description => "Classes must use PascalCase.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Rename classes to start with an uppercase letter and use PascalCase.";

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

            foreach (var cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                var name = cls.Identifier.Text;
                if (!PascalCaseRegex.IsMatch(name))
                {
                    var lineNum = cls.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: $"Class '{name}' should use PascalCase naming."));
                }
            }

            return issues;
        }
    }
}
