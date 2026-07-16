namespace ScanSharp.Core.Models.Database
{
    /// <summary>
    /// Represents a foreign key constraint and its column mapping.
    /// </summary>
    public class ForeignKeyMetadata
    {
        /// <summary>
        /// Name of the foreign key constraint.
        /// </summary>
        public string ConstraintName { get; set; }

        /// <summary>
        /// The referencing table name.
        /// </summary>
        public string ParentTable { get; set; }

        /// <summary>
        /// The referencing column name.
        /// </summary>
        public string ParentColumn { get; set; }

        /// <summary>
        /// The referenced table name.
        /// </summary>
        public string ReferencedTable { get; set; }

        /// <summary>
        /// The referenced column name.
        /// </summary>
        public string ReferencedColumn { get; set; }
    }
}
