using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR003: Flags any DECLARE CURSOR statements in T-SQL.
    /// </summary>
    public class CursorUsageRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR003";

        /// <inheritdoc/>
        public override string Description => "Using CURSOR for row-by-row processing is a performance anti-pattern.";

        /// <inheritdoc/>
        public override string Category => "Performance";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new CursorVisitor();
            fragment.Accept(visitor);

            foreach (var node in visitor.Nodes)
            {
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine));
            }

            return issues;
        }

        private class CursorVisitor : TSqlFragmentVisitor
        {
            public List<DeclareCursorStatement> Nodes { get; } = new List<DeclareCursorStatement>();

            public override void Visit(DeclareCursorStatement node)
            {
                Nodes.Add(node);
                base.Visit(node);
            }
        }
    }
}
