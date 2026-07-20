using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR004: Flags dynamic SQL executions built via string concatenation with variables (SQL Injection risk).
    /// </summary>
    public class DynamicSqlParameterizationRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR004";

        /// <inheritdoc/>
        public override string Description => "Dynamic SQL built using string concatenation with parameters represents a SQL Injection risk.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new DynamicSqlVisitor();
            fragment.Accept(visitor);

            foreach (var node in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine));
            }

            return issues;
        }

        private class DynamicSqlVisitor : TSqlFragmentVisitor
        {
            private readonly HashSet<string> _taintedVariables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public List<TSqlFragment> Violations { get; } = new List<TSqlFragment>();

            public override void Visit(DeclareVariableElement node)
            {
                if (!_visited.Add(node)) return;
                if (node.VariableName != null && IsConcatenatedWithVariable(node.Value))
                {
                    _taintedVariables.Add(node.VariableName.Value);
                }
                base.Visit(node);
            }

            public override void Visit(SetVariableStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.Variable != null && IsConcatenatedWithVariable(node.Expression))
                {
                    _taintedVariables.Add(node.Variable.Name);
                }
                base.Visit(node);
            }

            public override void Visit(SelectSetVariable node)
            {
                if (!_visited.Add(node)) return;
                if (node.Variable != null && IsConcatenatedWithVariable(node.Expression))
                {
                    _taintedVariables.Add(node.Variable.Name);
                }
                base.Visit(node);
            }

            public override void Visit(ExecuteStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.ExecuteSpecification == null) return;

                var entity = node.ExecuteSpecification.ExecutableEntity;
                if (entity is ExecutableStringList stringList)
                {
                    // This is EXEC(@sql)
                    foreach (var expr in stringList.Strings)
                    {
                        if (expr is VariableReference varRef)
                        {
                            if (_taintedVariables.Contains(varRef.Name))
                            {
                                Violations.Add(node);
                                break;
                            }
                        }
                        else if (IsConcatenatedWithVariable(expr as ScalarExpression))
                        {
                            Violations.Add(node);
                            break;
                        }
                    }
                }
                else if (entity is ExecutableProcedureReference procRef)
                {
                    // This is EXEC sp_executesql @sql, ...
                    var procName = procRef.ProcedureReference?.ProcedureVariable?.Name 
                                   ?? procRef.ProcedureReference?.ProcedureReference?.Name?.BaseIdentifier?.Value;

                    if (procName != null && (procName.EndsWith("sp_executesql", StringComparison.OrdinalIgnoreCase)))
                    {
                        if (procRef.Parameters.Count > 0)
                        {
                            var firstParam = procRef.Parameters[0].ParameterValue;
                            if (firstParam is VariableReference varRef)
                            {
                                if (_taintedVariables.Contains(varRef.Name))
                                {
                                    Violations.Add(node);
                                }
                            }
                            else if (IsConcatenatedWithVariable(firstParam as ScalarExpression))
                            {
                                Violations.Add(node);
                            }
                        }
                    }
                }

                base.Visit(node);
            }

            private static bool IsConcatenatedWithVariable(ScalarExpression expression)
            {
                if (expression == null) return false;
                var visitor = new ConcatenationVisitor();
                expression.Accept(visitor);
                return visitor.HasConcatenationWithVariable;
            }

            private class ConcatenationVisitor : TSqlFragmentVisitor
            {
                private readonly HashSet<TSqlFragment> _visitedConcat = new HashSet<TSqlFragment>();

                public bool HasConcatenationWithVariable { get; private set; }

                public override void Visit(BinaryExpression node)
                {
                    if (!_visitedConcat.Add(node)) return;

                    if (node.BinaryExpressionType == BinaryExpressionType.Add)
                    {
                        if (IsOrContainsVariable(node.FirstExpression) || IsOrContainsVariable(node.SecondExpression))
                        {
                            HasConcatenationWithVariable = true;
                        }
                    }
                    base.Visit(node);
                }

                private bool IsOrContainsVariable(ScalarExpression expr)
                {
                    if (expr is VariableReference) return true;

                    var childVisitor = new VariableCheckVisitor();
                    expr.Accept(childVisitor);
                    return childVisitor.HasVariable;
                }
            }

            private class VariableCheckVisitor : TSqlFragmentVisitor
            {
                private readonly HashSet<TSqlFragment> _visitedCheck = new HashSet<TSqlFragment>();

                public bool HasVariable { get; private set; }

                public override void Visit(VariableReference node)
                {
                    if (!_visitedCheck.Add(node)) return;
                    HasVariable = true;
                    base.Visit(node);
                }
            }
        }
    }
}
