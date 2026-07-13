using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents an interface discovered within a project.
    /// </summary>
    public class InterfaceModel
    {
        public string Name { get; set; } = string.Empty;

        public string Namespace { get; set; } = string.Empty;

        public List<MethodModel> Methods { get; set; } = new List<MethodModel>();
    }
}
