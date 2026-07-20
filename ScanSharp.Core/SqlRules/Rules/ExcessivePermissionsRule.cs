using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR005: Flags procedures/functions using EXECUTE AS OWNER or WITH EXECUTE AS.
    /// </summary>
    public class ExcessivePermissionsRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR005";

        /// <inheritdoc/>
        public override string Description => "Stored procedure uses EXECUTE AS OWNER or WITH EXECUTE AS clause which flags high execution privileges.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new ExecuteAsVisitor();
            fragment.Accept(visitor);

            foreach (var node in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine));
            }
            return issues;
        }

        private class ExecuteAsVisitor : TSqlFragmentVisitor
        {
            public List<TSqlFragment> Violations { get; } = new List<TSqlFragment>();

            public override void Visit(ExecuteAsClause node)
            {
                Violations.Add(node);
                base.Visit(node);
            }
        }
    }
}
