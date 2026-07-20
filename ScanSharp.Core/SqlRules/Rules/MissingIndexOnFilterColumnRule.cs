using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using ScanSharp.Core.Models.Database;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.SqlRules.Rules
{
    /// <summary>
    /// SR009: Flags columns in WHERE clauses that are not indexed, nor part of PK/FK mappings.
    /// </summary>
    public class MissingIndexOnFilterColumnRule : SqlReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SR009";

        /// <inheritdoc/>
        public override string Description => "WHERE clause filters on a column that is not part of any primary key, foreign key, or table index.";

        /// <inheritdoc/>
        public override string Category => "Performance";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, DatabaseModel dbModel = null)
        {
            var issues = new List<CodeIssue>();
            var visitor = new FilterColumnVisitor(dbModel);
            fragment.Accept(visitor);

            foreach (var node in visitor.Violations)
            {
                var columnName = node.MultiPartIdentifier.Identifiers.Last().Value;
                issues.Add(CreateIssue(sourceText, objectName, node.StartLine,
                    description: $"Column '{columnName}' used in WHERE clause filter may be missing an index.",
                    recommendation: "Ensure this column is indexed (or part of PK/FK) if it is frequently used as a query filter."));
            }
            return issues;
        }

        private class FilterColumnVisitor : TSqlFragmentVisitor
        {
            private readonly DatabaseModel _dbModel;
            private readonly List<string> _queryTables = new List<string>();
            private readonly HashSet<TSqlFragment> _visited = new HashSet<TSqlFragment>();

            public List<ColumnReferenceExpression> Violations { get; } = new List<ColumnReferenceExpression>();

            public FilterColumnVisitor(DatabaseModel dbModel)
            {
                _dbModel = dbModel;
            }

            public override void Visit(NamedTableReference node)
            {
                if (!_visited.Add(node)) return;
                if (node.SchemaObject != null)
                {
                    _queryTables.Add(node.SchemaObject.BaseIdentifier.Value);
                }
                base.Visit(node);
            }

            public override void Visit(WhereClause node)
            {
                if (!_visited.Add(node)) return;

                var colVisitor = new ColumnReferenceVisitor();
                node.Accept(colVisitor);

                foreach (var colRef in colVisitor.Columns)
                {
                    var columnName = colRef.MultiPartIdentifier.Identifiers.Last().Value;

                    if (_dbModel != null)
                    {
                        bool isIndexedOrPkFk = false;
                        bool colFound = false;

                        foreach (var tableName in _queryTables)
                        {
                            var tableMeta = _dbModel.Tables.FirstOrDefault(t => 
                                string.Equals(t.TableName, tableName, StringComparison.OrdinalIgnoreCase));
                            if (tableMeta != null)
                            {
                                var colMeta = tableMeta.Columns.FirstOrDefault(c => 
                                    string.Equals(c.ColumnName, columnName, StringComparison.OrdinalIgnoreCase));
                                if (colMeta != null)
                                {
                                    colFound = true;
                                    if (colMeta.IsPrimaryKey || colMeta.IsForeignKey || 
                                        tableMeta.IndexedColumns.Contains(columnName))
                                    {
                                        isIndexedOrPkFk = true;
                                        break;
                                    }
                                }
                            }
                        }

                        if (colFound && !isIndexedOrPkFk)
                        {
                            Violations.Add(colRef);
                        }
                    }
                    else
                    {
                        if (!IsTypicalIndexedColumnName(columnName))
                        {
                            Violations.Add(colRef);
                        }
                    }
                }

                base.Visit(node);
            }

            private static bool IsTypicalIndexedColumnName(string columnName)
            {
                if (string.Equals(columnName, "ID", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(columnName, "Code", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(columnName, "Key", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                return columnName.EndsWith("Id", StringComparison.OrdinalIgnoreCase) ||
                       columnName.EndsWith("ID", StringComparison.OrdinalIgnoreCase) ||
                       columnName.EndsWith("Key", StringComparison.OrdinalIgnoreCase) ||
                       columnName.EndsWith("Code", StringComparison.OrdinalIgnoreCase);
            }

            private class ColumnReferenceVisitor : TSqlFragmentVisitor
            {
                public List<ColumnReferenceExpression> Columns { get; } = new List<ColumnReferenceExpression>();

                public override void Visit(ColumnReferenceExpression node)
                {
                    if (node.MultiPartIdentifier != null && node.MultiPartIdentifier.Identifiers.Count > 0)
                    {
                        Columns.Add(node);
                    }
                    base.Visit(node);
                }
            }
        }
    }
}
