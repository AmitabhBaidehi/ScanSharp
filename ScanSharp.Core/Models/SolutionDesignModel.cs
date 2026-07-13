using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents the full extracted design structure of a solution.
    /// </summary>
    public class SolutionDesignModel
    {
        public string SolutionName { get; set; } = string.Empty;

        public List<ProjectDesignModel> Projects { get; set; } = new List<ProjectDesignModel>();

        public List<DependencyModel> Dependencies { get; set; } = new List<DependencyModel>();
    }
}
