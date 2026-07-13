using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a complete solution discovered during scanning, containing
    /// all projects and metadata about the scan target.
    /// </summary>
    public class SolutionModel
    {
        /// <summary>Gets or sets the display name of the solution.</summary>
        public string SolutionName { get; set; } = string.Empty;

        /// <summary>Gets or sets the absolute file path to the .sln file or root folder.</summary>
        public string SolutionPath { get; set; } = string.Empty;

        /// <summary>Gets or sets the list of projects found within the solution.</summary>
        public List<ProjectModel> Projects { get; set; } = new List<ProjectModel>();

        /// <summary>
        /// Gets the total number of files across all projects in the solution.
        /// </summary>
        public int TotalFileCount => Projects.Sum(p => p.Files.Count);

        /// <summary>Gets or sets the date and time when the scan was initiated.</summary>
        public DateTime ScanDate { get; set; }
    }
}
