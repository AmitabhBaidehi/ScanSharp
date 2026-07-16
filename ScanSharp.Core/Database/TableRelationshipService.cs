using ScanSharp.Core.Models.Database;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Database
{
    /// <summary>
    /// Service to construct table-centric incoming and outgoing relationship trees.
    /// Handles self-references, circular cycles, and traversal depth limits.
    /// </summary>
    public class TableRelationshipService
    {
        private const int MaxDepth = 5;

        /// <summary>
        /// Builds hierarchical incoming and outgoing relationship trees for a root table.
        /// </summary>
        public List<RelationshipNode> BuildRelationshipTree(string rootTable, List<ForeignKeyMetadata> allForeignKeys)
        {
            var rootNodes = new List<RelationshipNode>();
            if (string.IsNullOrEmpty(rootTable) || allForeignKeys == null) return rootNodes;

            // Outgoing references (tables that rootTable references)
            var outgoingRoot = new RelationshipNode { Text = "Outgoing References (referenced by this table)" };
            BuildOutgoingTree(rootTable, allForeignKeys, outgoingRoot.Children, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rootTable }, 1);
            if (outgoingRoot.Children.Any())
            {
                rootNodes.Add(outgoingRoot);
            }
            else
            {
                outgoingRoot.Children.Add(new RelationshipNode { Text = "(None)" });
                rootNodes.Add(outgoingRoot);
            }

            // Incoming references (tables that reference rootTable)
            var incomingRoot = new RelationshipNode { Text = "Incoming References (tables referencing this table)" };
            BuildIncomingTree(rootTable, allForeignKeys, incomingRoot.Children, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rootTable }, 1);
            if (incomingRoot.Children.Any())
            {
                rootNodes.Add(incomingRoot);
            }
            else
            {
                incomingRoot.Children.Add(new RelationshipNode { Text = "(None)" });
                rootNodes.Add(incomingRoot);
            }

            return rootNodes;
        }

        private void BuildOutgoingTree(string currentTable, List<ForeignKeyMetadata> allForeignKeys, List<RelationshipNode> nodes, HashSet<string> path, int depth)
        {
            if (depth > MaxDepth)
            {
                nodes.Add(new RelationshipNode { Text = "... depth limit reached (capping at 5 levels)" });
                return;
            }

            var outgoingFks = allForeignKeys
                .Where(fk => string.Equals(fk.ParentTable, currentTable, StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var fk in outgoingFks)
            {
                var referencedTable = fk.ReferencedTable;
                var relationshipText = $"→ References: {referencedTable} ({fk.ParentColumn} -> {fk.ReferencedColumn}) via {fk.ConstraintName}";

                var node = new RelationshipNode { Text = relationshipText };
                nodes.Add(node);

                // Handle self-reference
                if (string.Equals(referencedTable, currentTable, StringComparison.OrdinalIgnoreCase))
                {
                    node.Children.Add(new RelationshipNode { Text = "[Self-reference detected]" });
                    continue;
                }

                // Handle circular reference
                if (path.Contains(referencedTable))
                {
                    node.Children.Add(new RelationshipNode { Text = $"[Cycle detected: {referencedTable}]" });
                    continue;
                }

                // Recurse
                var newPath = new HashSet<string>(path, StringComparer.OrdinalIgnoreCase) { referencedTable };
                BuildOutgoingTree(referencedTable, allForeignKeys, node.Children, newPath, depth + 1);
            }
        }

        private void BuildIncomingTree(string currentTable, List<ForeignKeyMetadata> allForeignKeys, List<RelationshipNode> nodes, HashSet<string> path, int depth)
        {
            if (depth > MaxDepth)
            {
                nodes.Add(new RelationshipNode { Text = "... depth limit reached (capping at 5 levels)" });
                return;
            }

            var incomingFks = allForeignKeys
                .Where(fk => string.Equals(fk.ReferencedTable, currentTable, StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var fk in incomingFks)
            {
                var parentTable = fk.ParentTable;
                var relationshipText = $"← Referenced By: {parentTable} ({fk.ParentColumn} -> {fk.ReferencedColumn}) via {fk.ConstraintName}";

                var node = new RelationshipNode { Text = relationshipText };
                nodes.Add(node);

                // Handle self-reference
                if (string.Equals(parentTable, currentTable, StringComparison.OrdinalIgnoreCase))
                {
                    node.Children.Add(new RelationshipNode { Text = "[Self-reference detected]" });
                    continue;
                }

                // Handle circular reference
                if (path.Contains(parentTable))
                {
                    node.Children.Add(new RelationshipNode { Text = $"[Cycle detected: {parentTable}]" });
                    continue;
                }

                // Recurse
                var newPath = new HashSet<string>(path, StringComparer.OrdinalIgnoreCase) { parentTable };
                BuildIncomingTree(parentTable, allForeignKeys, node.Children, newPath, depth + 1);
            }
        }
    }
}
