using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Naming
{
    /// <summary>
    /// CR018 — Boolean variables must use meaningful prefixes.
    /// Detection: [ROSLYN-AST] — Checks all bool variable and property declarations
    /// for prefixes: is, has, can, should, enable, allow, show.
    /// </summary>
    public class BooleanNamingRule : CodeReviewRuleBase
    {
        private static readonly string[] RequiredPrefixes = { "is", "has", "can", "should", "enable", "allow", "show" };

        /// <inheritdoc/>
        public override string RuleId => "CR018";

        /// <inheritdoc/>
        public override string Description => "Boolean variables must use meaningful prefixes.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Prefix boolean variables with is, has, can, should, enable, allow, or show (e.g. isVisible, hasData).";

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

            if (context.SyntaxTree is null || context.SemanticModel is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            // Properties
            foreach (var prop in root.DescendantNodes().OfType<PropertyDeclarationSyntax>())
            {
                if (IsBooleanType(prop.Type))
                {
                    CheckName(prop.Identifier.Text, prop.Identifier.GetLocation(), context, issues);
                }
            }

            // Local variables and fields
            foreach (var variable in root.DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                var parent = variable.Parent as VariableDeclarationSyntax;
                if (parent != null && IsBooleanType(parent.Type))
                {
                    CheckName(variable.Identifier.Text, variable.Identifier.GetLocation(), context, issues);
                }
            }

            return issues;
        }

        private void CheckName(string name, Location location, FileContext context, List<CodeIssue> issues)
        {
            // Remove underscore prefix for private fields before checking
            var effectiveName = name.TrimStart('_');
            
            // Convert to lowercase to check prefix case-insensitively if needed, 
            // but standard recommends "isSomething" or "IsSomething" (Pascal for properties, camel for locals)
            bool startsWithRequiredPrefix = RequiredPrefixes.Any(p =>
                effectiveName.StartsWith(p, StringComparison.OrdinalIgnoreCase) && 
                effectiveName.Length > p.Length && 
                char.IsUpper(effectiveName[p.Length]));

            if (!startsWithRequiredPrefix)
            {
                var lineNum = location.GetLineSpan().StartLinePosition.Line + 1;
                issues.Add(CreateIssue(context, lineNum, 
                    description: $"Boolean variable '{name}' should use a meaningful prefix (is, has, can, etc.)."));
            }
        }

        private static bool IsBooleanType(TypeSyntax type)
        {
            if (type is PredefinedTypeSyntax pts && pts.Keyword.IsKind(SyntaxKind.BoolKeyword))
                return true;

            if (type is IdentifierNameSyntax ins && ins.Identifier.Text == "Boolean")
                return true;

            if (type is QualifiedNameSyntax qns && qns.ToString() == "System.Boolean")
                return true;

            return false;
        }
    }
}
