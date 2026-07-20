using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR006: Flags parameters used in LIKE clauses or dynamic SQL concatenation without preceding IF validation statements.
    /// </summary>
    public class MissingInputValidationRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR006";

        /// <inheritdoc/>
        public override string Description => "Parameter used in dynamic SQL or LIKE clause lacks input validation checks (length, type, NULL, or sanitization).";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new ValidationVisitor();
            fragment.Accept(visitor);

            foreach (var node in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine));
            }
            return issues;
        }

        private class ValidationVisitor : TSqlFragmentVisitor
        {
            private readonly HashSet<string> _parameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> _validatedParameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public List<TSqlFragment> Violations { get; } = new List<TSqlFragment>();

            public override void Visit(CreateProcedureStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.Parameters != null)
                {
                    foreach (var param in node.Parameters)
                    {
                        param.Accept(this);
                    }
                }
                base.Visit(node);
            }

            public override void Visit(CreateFunctionStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.Parameters != null)
                {
                    foreach (var param in node.Parameters)
                    {
                        param.Accept(this);
                    }
                }
                base.Visit(node);
            }

            public override void Visit(AlterProcedureStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.Parameters != null)
                {
                    foreach (var param in node.Parameters)
                    {
                        param.Accept(this);
                    }
                }
                base.Visit(node);
            }

            public override void Visit(AlterFunctionStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.Parameters != null)
                {
                    foreach (var param in node.Parameters)
                    {
                        param.Accept(this);
                    }
                }
                base.Visit(node);
            }

            public override void Visit(ProcedureParameter node)
            {
                if (!_visited.Add(node)) return;
                if (node.VariableName != null)
                {
                    _parameters.Add(node.VariableName.Value);
                }
                base.Visit(node);
            }

            public override void Visit(IfStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.Predicate != null)
                {
                    var varVisitor = new VariableCheckVisitor();
                    node.Predicate.Accept(varVisitor);
                    foreach (var varName in varVisitor.ReferencedVariables)
                    {
                        _validatedParameters.Add(varName);
                    }
                }
                base.Visit(node);
            }

            public override void Visit(LikePredicate node)
            {
                if (!_visited.Add(node)) return;
                if (node.SecondExpression != null)
                {
                    var varVisitor = new VariableCheckVisitor();
                    node.SecondExpression.Accept(varVisitor);
                    foreach (var varName in varVisitor.ReferencedVariables)
                    {
                        if (_parameters.Contains(varName) && !_validatedParameters.Contains(varName))
                        {
                            Violations.Add(node);
                        }
                    }
                }
                base.Visit(node);
            }

            public override void Visit(DeclareVariableElement node)
            {
                if (node is ProcedureParameter) return;
                if (!_visited.Add(node)) return;
                if (node.Value != null)
                {
                    var varVisitor = new VariableCheckVisitor();
                    node.Value.Accept(varVisitor);
                    foreach (var varName in varVisitor.ReferencedVariables)
                    {
                        if (_parameters.Contains(varName) && !_validatedParameters.Contains(varName))
                        {
                            Violations.Add(node);
                        }
                    }
                }
                base.Visit(node);
            }

            public override void Visit(SetVariableStatement node)
            {
                if (!_visited.Add(node)) return;
                if (node.Expression != null)
                {
                    var varVisitor = new VariableCheckVisitor();
                    node.Expression.Accept(varVisitor);
                    foreach (var varName in varVisitor.ReferencedVariables)
                    {
                        if (_parameters.Contains(varName) && !_validatedParameters.Contains(varName))
                        {
                            Violations.Add(node);
                        }
                    }
                }
                base.Visit(node);
            }

            private class VariableCheckVisitor : TSqlFragmentVisitor
            {
                public HashSet<string> ReferencedVariables { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                public override void Visit(VariableReference node)
                {
                    ReferencedVariables.Add(node.Name);
                    base.Visit(node);
                }
            }
        }
    }
}
