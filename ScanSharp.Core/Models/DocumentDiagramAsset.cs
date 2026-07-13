namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a rendered diagram asset that can be embedded into exported documents.
    /// </summary>
    public class DocumentDiagramAsset
    {
        /// <summary>Stable identifier used by document generators.</summary>
        public string Key { get; set; }

        /// <summary>User-facing diagram title.</summary>
        public string Title { get; set; }

        /// <summary>Caption shown under the rendered diagram.</summary>
        public string Caption { get; set; }

        /// <summary>Absolute or relative image path for the rendered diagram.</summary>
        public string ImagePath { get; set; }

        /// <summary>Absolute or relative SVG path for vector-friendly exports.</summary>
        public string SvgPath { get; set; }
    }
}
