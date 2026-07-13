using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a method signature extracted from source code.
    /// </summary>
    public class MethodModel
    {
        public string Name { get; set; } = string.Empty;

        public string ReturnType { get; set; } = string.Empty;

        public List<string> Parameters { get; set; } = new List<string>();

        public string AccessModifier { get; set; } = "private";
    }
}
