using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR008: Flags stored procedures with multiple data modifications missing preceding SET NOCOUNT ON.
    /// </summary>
    public class MissingSetNoCountOnRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR008";

        /// <inheritdoc/>
        public override string Description => "Stored procedure with multiple data-modifying statements is missing SET NOCOUNT ON, incurring network round-trip overhead.";

        /// <inheritdoc/>
        public override string Category => "Performance";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new NoCountVisitor();
            fragment.Accept(visitor);

            if (visitor.ModificationsCount >= 2 && !visitor.HasSetNoCountOn)
            {
                int line = visitor.FirstModificationLine > 0 ? visitor.FirstModificationLine : fragment.StartLine;
                issues.Add(CreateIssue(sourceText, objectName, line));
            }
            return issues;
        }

        private class NoCountVisitor : TSqlFragmentVisitor
        {
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public bool HasSetNoCountOn { get; private set; }
            public int ModificationsCount { get; private set; }
            public int FirstModificationLine { get; private set; } = -1;

            public override void Visit(PredicateSetStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.IsOn && (node.Options & SetOptions.NoCount) == SetOptions.NoCount)
                {
                    if (ModificationsCount == 0)
                    {
                        HasSetNoCountOn = true;
                    }
                }
                base.Visit(node);
            }

            private void RegisterModification(TSqlFragment node)
            {
                if (!_visited.Add(node)) return;
                ModificationsCount++;
                if (FirstModificationLine == -1)
                {
                    FirstModificationLine = node.StartLine;
                }
            }

            public override void Visit(InsertStatement node)
            {
                RegisterModification(node);
                base.Visit(node);
            }

            public override void Visit(UpdateStatement node)
            {
                RegisterModification(node);
                base.Visit(node);
            }

            public override void Visit(DeleteStatement node)
            {
                RegisterModification(node);
                base.Visit(node);
            }

            public override void Visit(MergeStatement node)
            {
                RegisterModification(node);
                base.Visit(node);
            }
        }
    }
}
