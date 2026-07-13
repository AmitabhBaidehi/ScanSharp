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
    /// CR061 — Private fields must use _camelCase prefix (underscore + camelCase).
    /// Detection: [ROSLYN-AST] — finds private field declarations and checks that
    /// the identifier starts with an underscore followed by a lowercase letter.
    /// </summary>
    public class PrivateFieldPrefixRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR061";

        /// <inheritdoc/>
        public override string Description => "Private fields must use _camelCase naming (underscore prefix).";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Prefix private fields with an underscore and use camelCase, e.g. '_myField'.";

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

            foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
            {
                // Only check private fields (explicit or default)
                bool isPrivate = field.Modifiers.Any(m => m.Kind() == SyntaxKind.PrivateKeyword);
                bool hasAccessor = field.Modifiers.Any(m =>
                    m.Kind() == SyntaxKind.PublicKeyword ||
                    m.Kind() == SyntaxKind.ProtectedKeyword ||
                    m.Kind() == SyntaxKind.InternalKeyword);

                if (!isPrivate && hasAccessor) continue;

                // Skip constants and static readonly (often UPPER_CASE by convention)
                if (field.Modifiers.Any(m => m.Kind() == SyntaxKind.ConstKeyword)) continue;

                foreach (var variable in field.Declaration.Variables)
                {
                    var name = variable.Identifier.Text;

                    // Skip if already underscore-prefixed camelCase
                    if (name.Length >= 2 && name[0] == '_' && char.IsLower(name[1]))
                        continue;

                    // Skip single underscore or backing fields for auto-properties
                    if (name == "_") continue;

                    var lineNum = variable.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    var suggested = "_" + char.ToLower(name[0]) + (name.Length > 1 ? name.Substring(1) : "");
                    issues.Add(CreateIssue(context, lineNum,
                        description: $"Private field '{name}' should use _camelCase naming (e.g. '{suggested}')."));
                }
            }

            return issues;
        }
    }
}
