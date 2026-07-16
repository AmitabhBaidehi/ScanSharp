using System.Collections.Generic;

namespace ScanSharp.Core.Models.Database
{
    /// <summary>
    /// Represents a node in the table-centric relationship hierarchy tree.
    /// </summary>
    public class RelationshipNode
    {
        /// <summary>
        /// Text representation of the relationship.
        /// </summary>
        public string Text { get; set; }

        /// <summary>
        /// Child relationship nodes in the tree.
        /// </summary>
        public List<RelationshipNode> Children { get; set; } = new List<RelationshipNode>();
    }
}
