using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Aggregated enterprise insights derived from the design model.
    /// </summary>
    public class CodebaseInsightsModel
    {
        public int TotalClasses { get; set; }

        public int TotalInterfaces { get; set; }

        public double AverageMethodsPerClass { get; set; }

        public string LargestProject { get; set; } = string.Empty;

        public int LargestProjectClassCount { get; set; }

        public List<LayerClassificationModel> LayerClassifications { get; set; } = new List<LayerClassificationModel>();

        public string ArchitectureSummary { get; set; } = string.Empty;
    }
}
