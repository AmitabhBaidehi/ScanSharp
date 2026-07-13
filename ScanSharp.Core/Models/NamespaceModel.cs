using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a namespace and its high-level contents.
    /// </summary>
    public class NamespaceModel
    {
        public string Name { get; set; } = string.Empty;

        public List<string> Classes { get; set; } = new List<string>();

        public List<string> Interfaces { get; set; } = new List<string>();
    }
}
