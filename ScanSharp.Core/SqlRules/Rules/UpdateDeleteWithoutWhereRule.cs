using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using ScanSharp.Core.Models.Database;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR010: Flags UPDATE or DELETE statements missing a WHERE clause.
    /// </summary>
    public class UpdateDeleteWithoutWhereRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR010";

        /// <inheritdoc/>
        public override string Description => "UPDATE or DELETE statement is missing a WHERE clause, risking accidental full-table data modification or loss.";

        /// <inheritdoc/>
        public override string Category => "Reliability";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new UpdateDeleteWhereVisitor();
            fragment.Accept(visitor);

            foreach (var item in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, item.Node.StartLine, 
                    description: $"{item.StatementType} statement missing WHERE clause. Add a WHERE clause to restrict affected rows."));
            }

            return issues;
        }

        private class UpdateDeleteWhereVisitor : TSqlFragmentVisitor
        {
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public List<(TSqlFragment Node, string StatementType)> Violations { get; } = new List<(TSqlFragment, string)>();

            public override void Visit(UpdateStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.UpdateSpecification?.WhereClause == null)
                {
                    Violations.Add((node, "UPDATE"));
                }
                base.Visit(node);
            }

            public override void Visit(DeleteStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.DeleteSpecification?.WhereClause == null)
                {
                    Violations.Add((node, "DELETE"));
                }
                base.Visit(node);
            }
        }
    }
}
