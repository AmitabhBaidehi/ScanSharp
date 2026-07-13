using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Naming
{
    /// <summary>
    /// CR063 — Interface names must start with "I".
    /// Detection: [ROSLYN-AST] — finds InterfaceDeclarationSyntax and checks
    /// that the identifier starts with a capital "I" followed by an uppercase letter.
    /// </summary>
    public class InterfacePrefixRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR063";

        /// <inheritdoc/>
        public override string Description => "Interface names must start with 'I' prefix.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Prefix interface names with 'I', e.g. 'IMyService' instead of 'MyService'.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Naming;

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

            foreach (var iface in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                var name = iface.Identifier.Text;

                // Must start with 'I' followed by an uppercase letter
                if (name.Length >= 2 && name[0] == 'I' && char.IsUpper(name[1]))
                    continue;

                var lineNum = iface.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                issues.Add(CreateIssue(context, lineNum,
                    description: $"Interface '{name}' must start with 'I' prefix (e.g. 'I{name}')."));
            }

            return issues;
        }
    }
}
