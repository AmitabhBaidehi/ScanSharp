using System.Collections.Generic;

namespace ScanSharp.Core.Models.Database
{
    /// <summary>
    /// Root metadata model containing all selected database information.
    /// </summary>
    public class DatabaseModel
    {
        /// <summary>
        /// Name of the database.
        /// </summary>
        public string DatabaseName { get; set; }

        /// <summary>
        /// The SQL Server version (ProductVersion string, e.g. "15.0.2000.5") of the connected instance.
        /// </summary>
        public string ServerVersion { get; set; }

        /// <summary>
        /// List of tables discovered in the database.
        /// </summary>
        public List<TableMetadata> Tables { get; set; } = new List<TableMetadata>();

        /// <summary>
        /// List of stored procedures and functions.
        /// </summary>
        public List<SqlObjectMetadata> Objects { get; set; } = new List<SqlObjectMetadata>();

        /// <summary>
        /// List of foreign key relationships between tables.
        /// </summary>
        public List<ForeignKeyMetadata> ForeignKeys { get; set; } = new List<ForeignKeyMetadata>();
    }
}
