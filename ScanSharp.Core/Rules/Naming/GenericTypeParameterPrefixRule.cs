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
    /// CR064 — Generic type parameters must start with "T".
    /// Detection: [ROSLYN-AST] — finds TypeParameterSyntax in class and method
    /// declarations, checks that the name starts with "T".
    /// </summary>
    public class GenericTypeParameterPrefixRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR064";

        /// <inheritdoc/>
        public override string Description => "Generic type parameters must start with 'T'.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Prefix generic type parameters with 'T', e.g. 'TKey', 'TValue', or simply 'T'.";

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

            foreach (var typeParam in root.DescendantNodes().OfType<TypeParameterSyntax>())
            {
                var name = typeParam.Identifier.Text;

                // Single letter "T" is valid; "T" + PascalCase is valid
                if (name.Length == 1 && name[0] == 'T') continue;
                if (name.Length >= 2 && name[0] == 'T' && char.IsUpper(name[1])) continue;

                var lineNum = typeParam.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                issues.Add(CreateIssue(context, lineNum,
                    description: $"Generic type parameter '{name}' should start with 'T' (e.g. 'T{name}')."));
            }

            return issues;
        }
    }
}
