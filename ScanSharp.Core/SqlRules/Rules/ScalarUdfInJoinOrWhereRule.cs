using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR007: Flags user-defined function calls inside WHERE clauses or JOIN search conditions.
    /// </summary>
    public class ScalarUdfInJoinOrWhereRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR007";

        /// <inheritdoc/>
        public override string Description => "Scalar user-defined function (UDF) is called inside a WHERE clause or JOIN condition, causing row-by-row execution.";

        /// <inheritdoc/>
        public override string Category => "Performance";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new UdfVisitor();
            fragment.Accept(visitor);

            foreach (var node in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine));
            }
            return issues;
        }

        private class UdfVisitor : TSqlFragmentVisitor
        {
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();
            public List<TSqlFragment> Violations { get; } = new List<TSqlFragment>();

            public override void Visit(WhereClause node)
            {
                if (!_visited.Add(node)) return;
                if (node.SearchCondition != null)
                {
                    var inner = new InnerUdfVisitor();
                    node.SearchCondition.Accept(inner);
                    Violations.AddRange(inner.Violations);
                }
                base.Visit(node);
            }

            public override void Visit(QualifiedJoin node)
            {
                if (!_visited.Add(node)) return;
                if (node.SearchCondition != null)
                {
                    var inner = new InnerUdfVisitor();
                    node.SearchCondition.Accept(inner);
                    Violations.AddRange(inner.Violations);
                }
                base.Visit(node);
            }
        }

        private class InnerUdfVisitor : TSqlFragmentVisitor
        {
            public List<TSqlFragment> Violations { get; } = new List<TSqlFragment>();
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public override void Visit(FunctionCall node)
            {
                if (!_visited.Add(node)) return;
                if (node.CallTarget != null)
                {
                    Violations.Add(node);
                }
                base.Visit(node);
            }
        }
    }
}
