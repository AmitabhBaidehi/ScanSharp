using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a single project within a solution, with metadata about
    /// its type and the list of scannable file paths it contains.
    /// </summary>
    public class ProjectModel
    {
        /// <summary>Gets or sets the display name of the project.</summary>
        public string ProjectName { get; set; } = string.Empty;
        /// <summary>Shortcut to ProjectName for consistent naming with solution/file models.</summary>
        public string Name => ProjectName;

        /// <summary>Gets or sets the absolute path to the .csproj file or project folder.</summary>
        public string ProjectPath { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the project type descriptor.
        /// Valid values: "WebForms", "SharePoint", "ClassLibrary", "Unknown".
        /// </summary>
        public string ProjectType { get; set; } = "Unknown";

        /// <summary>Gets or sets the list of absolute file paths belonging to this project.</summary>
        public List<string> Files { get; set; } = new List<string>();
    }
}
