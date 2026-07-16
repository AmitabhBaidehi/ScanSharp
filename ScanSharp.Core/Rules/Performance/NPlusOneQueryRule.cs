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
    /// CR094 — Detects N+1 query pattern inside loops.
    /// </summary>
    public class NPlusOneQueryRule : CodeReviewRuleBase
    {
        private static readonly string[] NPlusOneKeywords = 
        { 
            "ExecuteReader", "ExecuteNonQuery", "ExecuteScalar", "GetItems", "SPQuery", "SPList",
            ".ToList()", ".ToArray()", ".FirstOrDefault()", ".SingleOrDefault()", ".Any()"
        };

        /// <inheritdoc/>
        public override string RuleId => "CR094";

        /// <inheritdoc/>
        public override string Description => "N+1 query pattern: database or SPList/SPQuery execution made inside a loop";

        /// <inheritdoc/>
        protected override string Recommendation => "Fetch all required data in a single query outside the loop or batch operations.";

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
            var loops = root.DescendantNodes().Where(node => 
                node is ForStatementSyntax || 
                node is ForEachStatementSyntax || 
                node is WhileStatementSyntax);

            foreach (var loop in loops)
            {
                var body = GetLoopBody(loop);
                if (body == null) continue;

                var text = body.ToString();
                if (NPlusOneKeywords.Any(kw => text.Contains(kw)))
                {
                    var lineNum = loop.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, description: "N+1 query pattern detected inside a loop. Consider batching or fetching before loop."));
                }
            }

            return issues;
        }

        private static SyntaxNode GetLoopBody(SyntaxNode loop)
        {
            if (loop is ForStatementSyntax forStmt) return forStmt.Statement;
            if (loop is ForEachStatementSyntax feStmt) return feStmt.Statement;
            if (loop is WhileStatementSyntax whileStmt) return whileStmt.Statement;
            return null;
        }
    }
}
