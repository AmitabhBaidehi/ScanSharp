namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents the inferred architecture layer for a project.
    /// </summary>
    public class LayerClassificationModel
    {
        public string ProjectName { get; set; } = string.Empty;

        public string LayerName { get; set; } = string.Empty;
    }
}
