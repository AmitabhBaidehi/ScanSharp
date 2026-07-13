using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a frontend project discovered alongside .NET projects.
    /// </summary>
    public class FrontendProjectModel
    {
        public string Name { get; set; } = string.Empty;

        public string Framework { get; set; } = string.Empty;

        public string RootPath { get; set; } = string.Empty;

        public string PackageManager { get; set; } = string.Empty;

        public List<string> Scripts { get; set; } = new List<string>();
    }
}
