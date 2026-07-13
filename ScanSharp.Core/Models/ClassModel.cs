using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a class discovered within a project.
    /// </summary>
    public class ClassModel
    {
        public string Name { get; set; } = string.Empty;

        public string Namespace { get; set; } = string.Empty;

        public string AccessModifier { get; set; } = "internal";

        public string BaseClass { get; set; } = string.Empty;

        public List<string> Interfaces { get; set; } = new List<string>();

        public List<MethodModel> Methods { get; set; } = new List<MethodModel>();

        public List<PropertyModel> Properties { get; set; } = new List<PropertyModel>();
    }
}
