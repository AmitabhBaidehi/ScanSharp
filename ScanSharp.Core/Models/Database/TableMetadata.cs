using System.Collections.Generic;

namespace ScanSharp.Core.Models.Database
{
    /// <summary>
    /// Represents table level metadata.
    /// </summary>
    public class TableMetadata
    {
        /// <summary>
        /// Schema name (e.g. dbo).
        /// </summary>
        public string SchemaName { get; set; }

        /// <summary>
        /// Table name.
        /// </summary>
        public string TableName { get; set; }

        /// <summary>
        /// Fully qualified table name (Schema.Table).
        /// </summary>
        public string FullName => $"{SchemaName}.{TableName}";

        /// <summary>
        /// List of column schemas under this table.
        /// </summary>
        public List<ColumnMetadata> Columns { get; set; } = new List<ColumnMetadata>();

        /// <summary>
        /// Set of column names that are indexed on this table.
        /// </summary>
        public HashSet<string> IndexedColumns { get; set; } = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    }
}
