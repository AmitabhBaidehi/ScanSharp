using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using ScanSharp.Core.Models.Database;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR011: Flags WHERE/JOIN clauses containing leading wildcards in LIKE expressions (e.g. '%value').
    /// </summary>
    public class WildcardLeadingLikeRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR011";

        /// <inheritdoc/>
        public override string Description => "WHERE or JOIN clause contains a leading wildcard LIKE pattern (e.g. '%value'), preventing index seek operations.";

        /// <inheritdoc/>
        public override string Category => "Performance";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new LikeWildcardVisitor();
            fragment.Accept(visitor);

            foreach (var node in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine, 
                    description: "Leading wildcard in LIKE expression prevents index seek operations and forces a full table/index scan."));
            }

            return issues;
        }

        private class LikeWildcardVisitor : TSqlFragmentVisitor
        {
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public List<TSqlFragment> Violations { get; } = new List<TSqlFragment>();

            public override void Visit(LikePredicate node)
            {
                if (!_visited.Add(node)) return;

                if (node.SecondExpression is StringLiteral stringLiteral)
                {
                    var val = stringLiteral.Value;
                    if (!string.IsNullOrEmpty(val) && (val.StartsWith("%") || val.StartsWith("_")))
                    {
                        Violations.Add(node);
                    }
                }

                base.Visit(node);
            }
        }
    }
}
