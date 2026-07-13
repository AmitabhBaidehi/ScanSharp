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
    /// CR031 — Avoid unnecessary object creation.
    /// Detection: [ROSLYN-AST] — Finds ObjectCreationExpressionSyntax inside loop
    /// bodies for types: StringBuilder, List&lt;T&gt;, DataTable, SqlConnection.
    /// </summary>
    public class UnnecessaryObjectCreationRule : CodeReviewRuleBase
    {
        private static readonly string[] MonitoredTypes = 
        { 
            "StringBuilder", "List", "Dictionary", "DataTable", "DataSet", "SqlConnection" 
        };

        /// <inheritdoc/>
        public override string RuleId => "CR031";

        /// <inheritdoc/>
        public override string Description => "Avoid unnecessary object creation inside loops.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Move instantiation of objects like StringBuilder, List, or SqlConnection outside the loop if possible.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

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
            var loops = root.DescendantNodes().Where(node => 
                node is ForStatementSyntax || 
                node is ForEachStatementSyntax || 
                node is WhileStatementSyntax);

            foreach (var loop in loops)
            {
                var loopBody = GetLoopBody(loop);
                if (loopBody == null) continue;

                var creations = loopBody.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();

                foreach (var creation in creations)
                {
                    var typeName = creation.Type.ToString();
                    if (MonitoredTypes.Any(t => typeName.Contains(t)))
                    {
                        var lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "Creating unnecessary " + typeName + " object inside a loop wastes memory and impact performance."));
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
    }
}
