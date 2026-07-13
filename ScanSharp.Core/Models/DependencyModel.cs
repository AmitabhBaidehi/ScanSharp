namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a dependency edge between two projects.
    /// </summary>
    public class DependencyModel
    {
        public string FromProject { get; set; } = string.Empty;

        public string ToProject { get; set; } = string.Empty;
    }
}
