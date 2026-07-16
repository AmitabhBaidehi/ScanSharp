using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a group of duplicate code blocks found across the solution.
    /// </summary>
    public class DuplicateBlockResult
    {
        /// <summary>Gets or sets the normalized structural hash for this group.</summary>
        public string Hash { get; set; }

        /// <summary>Gets or sets the list of locations sharing this structure.</summary>
        public List<DuplicateLocation> Locations { get; set; } = new List<DuplicateLocation>();

        /// <summary>Gets or sets the similarity description (e.g. "Exact Match").</summary>
        public string Similarity { get; set; } = "Exact Match";

        /// <summary>Gets or sets a code snippet representative of this duplicate group.</summary>
        public string Snippet { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a specific location where a duplicate code block was found.
    /// </summary>
    public class DuplicateLocation
    {
        /// <summary>Gets or sets the absolute file path.</summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>Gets or sets the name of the method.</summary>
        public string MethodName { get; set; } = string.Empty;

        /// <summary>Gets or sets the 1-based start line number of the method.</summary>
        public int LineNumber { get; set; }
    }
}
