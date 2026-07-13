namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a project or assembly reference declared by a project.
    /// </summary>
    public class ProjectReferenceModel
    {
        public string Name { get; set; } = string.Empty;

        public string ReferencePath { get; set; } = string.Empty;

        public bool IsProjectReference { get; set; }
    }
}
