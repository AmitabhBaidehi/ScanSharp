using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using ScanSharp.Core.Models.Database;
using System;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR013: Flags calls to dangerous extended procedures or ad-hoc queries (xp_cmdshell, sp_OA*, OPENROWSET).
    /// </summary>
    public class DangerousExtendedProceduresRule : SqlReviewRuleBase
    {
        private static readonly HashSet<string> DangerousProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "xp_cmdshell", "sp_OACreate", "sp_OAMethod", "sp_OADestroy", 
            "sp_OAGetProperty", "sp_OASetProperty", "xp_regread", "xp_regwrite", "OPENROWSET", "OPENQUERY"
        };

        /// <inheritdoc/>
        public override string RuleId => "SR013";

        /// <inheritdoc/>
        public override string Description => "Call to dangerous extended procedure or ad-hoc query (xp_cmdshell, sp_OACreate, sp_OAMethod, OPENROWSET) detected.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new DangerousProcVisitor(DangerousProcs);
            fragment.Accept(visitor);

            foreach (var item in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, item.Node.StartLine, 
                    description: $"Dangerous extended procedure or ad-hoc query call detected: '{item.Name}'. Avoid system shell or COM object invocation in SQL routines."));
            }

            return issues;
        }

        private class DangerousProcVisitor : TSqlFragmentVisitor
        {
            private readonly HashSet<string> _dangerousProcs;
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public List<(TSqlFragment Node, string Name)> Violations { get; } = new List<(TSqlFragment, string)>();

            public DangerousProcVisitor(HashSet<string> dangerousProcs)
            {
                _dangerousProcs = dangerousProcs;
            }

            public override void Visit(ExecutableProcedureReference node)
            {
                if (!_visited.Add(node)) return;

                var procName = node.ProcedureReference?.ProcedureVariable?.Name 
                               ?? node.ProcedureReference?.ProcedureReference?.Name?.BaseIdentifier?.Value;

                if (!string.IsNullOrEmpty(procName) && _dangerousProcs.Contains(procName))
                {
                    Violations.Add((node, procName));
                }

                base.Visit(node);
            }

            public override void Visit(NamedTableReference node)
            {
                if (!_visited.Add(node)) return;

                var tableName = node.SchemaObject?.BaseIdentifier?.Value;
                if (!string.IsNullOrEmpty(tableName) && _dangerousProcs.Contains(tableName))
                {
                    Violations.Add((node, tableName));
                }

                base.Visit(node);
            }
        }
    }
}
