using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using ScanSharp.Core.Models.Database;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR012: Flags implicit column type conversions in WHERE/JOIN clauses by reusing DatabaseModel schema metadata.
    /// </summary>
    public class ImplicitColumnTypeConversionRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR012";

        /// <inheritdoc/>
        public override string Description => "Implicit column type conversion in WHERE or JOIN clause comparison forces an index scan.";

        /// <inheritdoc/>
        public override string Category => "Performance";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new ComparisonVisitor(dbModel);
            fragment.Accept(visitor);

            foreach (var item in visitor.Violations)
            {
                issues.Add(CreateIssue(sourceText, objectName, item.Node.StartLine, 
                    description: $"Implicit conversion risk on column '{item.ColumnName}': {item.Reason}"));
            }

            return issues;
        }

        private class ComparisonVisitor : TSqlFragmentVisitor
        {
            private readonly DatabaseModel _dbModel;
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public List<(TSqlFragment Node, string ColumnName, string Reason)> Violations { get; } = new List<(TSqlFragment, string, string)>();

            public ComparisonVisitor(DatabaseModel dbModel)
            {
                _dbModel = dbModel;
            }

            public override void Visit(BooleanComparisonExpression node)
            {
                if (!_visited.Add(node)) return;

                CheckComparison(node, node.FirstExpression, node.SecondExpression);
                CheckComparison(node, node.SecondExpression, node.FirstExpression);

                base.Visit(node);
            }

            private void CheckComparison(TSqlFragment parentNode, ScalarExpression expr1, ScalarExpression expr2)
            {
                if (expr1 is ColumnReferenceExpression colRef)
                {
                    var colName = colRef.MultiPartIdentifier?.Identifiers?.LastOrDefault()?.Value;
                    if (string.IsNullOrEmpty(colName)) return;

                    string colDataType = GetColumnTypeFromMetadata(colName);
                    if (string.IsNullOrEmpty(colDataType)) return;

                    colDataType = colDataType.ToUpperInvariant();

                    if (expr2 is StringLiteral stringLiteral)
                    {
                        // Check 1: Comparing NVARCHAR/NCHAR column to non-Unicode string literal (e.g. 'text' instead of N'text')
                        if ((colDataType.Contains("NVARCHAR") || colDataType.Contains("NCHAR")) && !stringLiteral.IsNational)
                        {
                            Violations.Add((parentNode, colName, $"Column is '{colDataType}' but comparison uses non-Unicode string literal 'text' without N prefix (use N'text')."));
                        }
                        // Check 2: Comparing numeric column (INT, BIGINT, DECIMAL) to string literal '123'
                        else if ((colDataType.Contains("INT") || colDataType.Contains("DECIMAL") || colDataType.Contains("NUMERIC") || colDataType.Contains("FLOAT")) && !stringLiteral.IsNational)
                        {
                            Violations.Add((parentNode, colName, $"Numeric column '{colDataType}' is compared against a string literal. Match data types to prevent index scan."));
                        }
                    }
                }
            }

            private string GetColumnTypeFromMetadata(string columnName)
            {
                if (_dbModel?.Tables == null) return null;

                foreach (var table in _dbModel.Tables)
                {
                    if (table.Columns != null)
                    {
                        var col = table.Columns.FirstOrDefault(c => string.Equals(c.ColumnName, columnName, StringComparison.OrdinalIgnoreCase));
                        if (col != null)
                        {
                            return col.DataType;
                        }
                    }
                }

                return null;
            }
        }
    }
}
