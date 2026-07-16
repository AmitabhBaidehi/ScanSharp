namespace ScanSharp.Core.Models.Database
{
    /// <summary>
    /// Represents table column schema metadata.
    /// </summary>
    public class ColumnMetadata
    {
        /// <summary>
        /// Name of the column.
        /// </summary>
        public string ColumnName { get; set; }

        /// <summary>
        /// Database data type of the column.
        /// </summary>
        public string DataType { get; set; }

        /// <summary>
        /// Whether the column is nullable.
        /// </summary>
        public bool IsNullable { get; set; }

        /// <summary>
        /// Whether the column is part of the primary key.
        /// </summary>
        public bool IsPrimaryKey { get; set; }

        /// <summary>
        /// Whether the column is a foreign key.
        /// </summary>
        public bool IsForeignKey { get; set; }
    }
}
