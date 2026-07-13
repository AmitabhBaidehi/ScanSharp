using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR023 — SQL queries must use parameterized queries.
    /// Detection: [ROSLYN-AST] + [REGEX] — Finds any SQL-like string being
    /// built with the + operator using non-constant variables.
    /// </summary>
    public class SqlInjectionRule : CodeReviewRuleBase
    {
        private static readonly Regex SqlPattern = new Regex(
            @"\b(SELECT|INSERT|UPDATE|DELETE)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR023";

        /// <inheritdoc/>
        public override string Description => "SQL queries must use parameterized queries.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Replace string-concatenated SQL with parameterized queries using SqlCommand.Parameters.Add().";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            // Check binary + expressions for SQL concatenation
            foreach (var binary in root.DescendantNodes().OfType<BinaryExpressionSyntax>())
            {
                if (binary.IsKind(SyntaxKind.AddExpression))
                {
                    if (binary.Left is LiteralExpressionSyntax literal && 
                        literal.IsKind(SyntaxKind.StringLiteralExpression) &&
                        SqlPattern.IsMatch(literal.ToString()))
                    {
                        var lineNum = binary.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "Potential SQL injection risk: SQL string built using concatenation instead of parameters."));
                    }
                }
            }

            // Also check interpolated strings for SQL patterns
            foreach (var interpolated in root.DescendantNodes().OfType<InterpolatedStringExpressionSyntax>())
            {
                if (SqlPattern.IsMatch(interpolated.ToString()))
                {
                    var lineNum = interpolated.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: "Potential SQL injection risk: SQL string built using interpolation instead of parameters."));
                }
            }

            return issues;
        }
    }
}
