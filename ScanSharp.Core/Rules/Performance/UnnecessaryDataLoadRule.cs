using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR035 — Avoid loading unnecessary data.
    /// Detection: [ROSLYN-AST] — Finds SQL queries or Entity Framework calls 
    /// using "SELECT *" or loading whole objects followed by simple property access.
    /// </summary>
    public class UnnecessaryDataLoadRule : CodeReviewRuleBase
    {
        private static readonly string[] FullLoadKeywords = { "SELECT *", ".ToList()", ".QueryAll()" };

        /// <inheritdoc/>
        public override string RuleId => "CR035";

        /// <inheritdoc/>
        public override string Description => "Avoid loading more data than needed.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Specify columns in SQL (avoid SELECT *) or use .Select(x => new { ... }) to project only needed data.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.CSharp || fileType == FileTypeTokens.Js; // Also for SP.JS

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.FileType == FileTypeTokens.CSharp && context.SyntaxTree != null)
            {
                var root = context.SyntaxTree.GetRoot();
                var rawStrings = root.DescendantNodes().OfType<LiteralExpressionSyntax>()
                                      .Where(l => l.IsKind(SyntaxKind.StringLiteralExpression));

                foreach (var str in rawStrings)
                {
                    if (str.ToString().IndexOf("SELECT *", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var lineNum = str.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "Unnecessary data load: Detected 'SELECT *'. Recommendation: Fetch only required columns."));
                    }
                }
            }
            else if (context.FileType == FileTypeTokens.Js)
            {
                // SP.JS: clientContext.load(item) without second argument
                for (int i = 0; i < context.Lines.Length; i++)
                {
                    if (context.Lines[i].Contains(".load(") && !context.Lines[i].Contains(","))
                    {
                        issues.Add(CreateIssue(context, i+1, 
                            description: "SP.JS load call retrieves all properties. Project specific fields with .load(items, 'Include(ID, Title)')"));
                    }
                }
            }

            return issues;
        }
    }
}
