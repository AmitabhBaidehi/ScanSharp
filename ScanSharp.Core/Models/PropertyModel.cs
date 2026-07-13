namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a property declared by a class.
    /// </summary>
    public class PropertyModel
    {
        public string Name { get; set; } = string.Empty;

        public string Type { get; set; } = string.Empty;

        public string AccessModifier { get; set; } = "private";
    }
}
