using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR030 — Avoid DB calls inside loops.
    /// Detection: [ROSLYN-AST] — Finds all For, ForEach, and While loops. 
    /// Inside each loop body, checks for DB methods (SqlCommand, ExecuteQuery, etc.).
    /// </summary>
    public class DbCallInLoopRule : CodeReviewRuleBase
    {
        private static readonly string[] DbInvocationKeywords = 
        { 
            "SqlCommand", "ExecuteQuery", "ExecuteNonQuery", "ExecuteScalar", "ExecuteReader",
            "SqlDataAdapter", "DataContext", "Save", "Add", "Update", "Delete",
            "SPQuery", "SPList", "GetItems"
        };

        /// <inheritdoc/>
        public override string RuleId => "CR030";

        /// <inheritdoc/>
        public override string Description => "Avoid DB calls or N+1 query patterns inside loops.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Fetch all required data before entering the loop with a single query, or use bulk operations.";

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
                var loopBody = GetLoopBody(loop);
                if (loopBody == null) continue;

                var invocations = loopBody.DescendantNodes().OfType<InvocationExpressionSyntax>();
                var creations = loopBody.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();

                foreach (var inv in invocations)
                {
                    if (IsDbInvocation(inv.ToString()))
                    {
                        var lineNum = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, description: "DB call inside a loop. This leads to N+1 query performance issues."));
                    }
                }

                foreach (var create in creations)
                {
                    if (IsDbInvocation(create.ToString()))
                    {
                        var lineNum = create.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, description: "Database-related object creation inside a loop."));
                    }
                }
            }

            return issues;
        }

        private static SyntaxNode GetLoopBody(SyntaxNode loop)
        {
            if (loop is ForStatementSyntax forStmt)     return forStmt.Statement;
            if (loop is ForEachStatementSyntax feStmt) return feStmt.Statement;
            if (loop is WhileStatementSyntax whileStmt) return whileStmt.Statement;
            return null;
        }

        private static bool IsDbInvocation(string text)
        {
            if (DbInvocationKeywords.Any(keyword => text.Contains(keyword)))
                return true;

            if ((text.Contains("db.") || text.Contains("dbContext") || text.Contains("Context.")) && 
                (text.Contains("ToList") || text.Contains("ToArray") || text.Contains("FirstOrDefault") || text.Contains("Any")))
            {
                return true;
            }

            return false;
        }
    }
}
