using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR001: Flags any SELECT * expressions in T-SQL.
    /// </summary>
    public class SelectStarRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR001";

        /// <inheritdoc/>
        public override string Description => "Avoid using SELECT * in stored procedures and functions.";

        /// <inheritdoc/>
        public override string Category => "Performance";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new SelectStarVisitor();
            fragment.Accept(visitor);

            foreach (var node in visitor.Nodes)
            {
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine));
            }

            return issues;
        }

        private class SelectStarVisitor : TSqlFragmentVisitor
        {
            public List<SelectStarExpression> Nodes { get; } = new List<SelectStarExpression>();

            public override void Visit(SelectStarExpression node)
            {
                Nodes.Add(node);
                base.Visit(node);
            }
        }
    }
}
