using System.Collections.Generic;

namespace ScanSharp.Core.Models.Database
{
    /// <summary>
    /// Represents routine level metadata (Stored Procedures and Functions).
    /// </summary>
    public class SqlObjectMetadata
    {
        /// <summary>
        /// Schema name (e.g. dbo).
        /// </summary>
        public string SchemaName { get; set; }

        /// <summary>
        /// Name of the procedure or function.
        /// </summary>
        public string ObjectName { get; set; }

        /// <summary>
        /// Fully qualified name (Schema.Object).
        /// </summary>
        public string FullName => $"{SchemaName}.{ObjectName}";

        /// <summary>
        /// Object type description (e.g. "PROCEDURE", "FUNCTION").
        /// </summary>
        public string ObjectType { get; set; }

        /// <summary>
        /// Whether the routine code is encrypted on the server (WITH ENCRYPTION).
        /// </summary>
        public bool IsEncrypted { get; set; }

        /// <summary>
        /// List of parameters with their data types.
        /// </summary>
        public List<string> Parameters { get; set; } = new List<string>();
    }
}
