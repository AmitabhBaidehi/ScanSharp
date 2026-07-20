using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR002: Flags any INSERT, UPDATE, DELETE, or MERGE statements not protected by a TRY/CATCH block.
    /// </summary>
    public class MissingErrorHandlingRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR002";

        /// <inheritdoc/>
        public override string Description => "Data-modifying statement (INSERT/UPDATE/DELETE/MERGE) is missing surrounding TRY/CATCH blocks.";

        /// <inheritdoc/>
        public override string Category => "Reliability";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new DataModificationVisitor();
            fragment.Accept(visitor);

            foreach (var node in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine));
            }

            return issues;
        }

        private class DataModificationVisitor : TSqlFragmentVisitor
        {
            private bool _inTryBlock;
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public List<TSqlFragment> Violations { get; } = new List<TSqlFragment>();

            public override void Visit(TryCatchStatement node)
            {
                if (!_visited.Add(node)) return;

                var oldInTry = _inTryBlock;

                // Mark TRY block as protected
                _inTryBlock = true;
                if (node.TryStatements != null)
                {
                    node.TryStatements.Accept(this);
                }

                // CATCH block is not protected (usually handles rollback/log)
                _inTryBlock = false;
                if (node.CatchStatements != null)
                {
                    node.CatchStatements.Accept(this);
                }

                _inTryBlock = oldInTry;
            }

            public override void Visit(InsertStatement node)
            {
                if (!_visited.Add(node)) return;
                if (!_inTryBlock)
                {
                    Violations.Add(node);
                }
                base.Visit(node);
            }

            public override void Visit(UpdateStatement node)
            {
                if (!_visited.Add(node)) return;
                if (!_inTryBlock)
                {
                    Violations.Add(node);
                }
                base.Visit(node);
            }

            public override void Visit(DeleteStatement node)
            {
                if (!_visited.Add(node)) return;
                if (!_inTryBlock)
                {
                    Violations.Add(node);
                }
                base.Visit(node);
            }

            public override void Visit(MergeStatement node)
            {
                if (!_visited.Add(node)) return;
                if (!_inTryBlock)
                {
                    Violations.Add(node);
                }
                base.Visit(node);
            }
        }
    }
}
