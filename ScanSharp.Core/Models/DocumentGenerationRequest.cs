using System;
using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Supported design document types.
    /// </summary>
    public enum DocumentType
    {
        /// <summary>Project README / overview document.</summary>
        Readme,
        /// <summary>High-level design document.</summary>
        Hld,
        /// <summary>Low-level design document.</summary>
        Lld
    }

    /// <summary>
    /// Supported document export formats.
    /// </summary>
    public enum DocumentFormat
    {
        /// <summary>Markdown (.md)</summary>
        Markdown,
        /// <summary>Adobe PDF (.pdf)</summary>
        Pdf,
        /// <summary>Microsoft Word (.docx)</summary>
        Word
    }

    /// <summary>
    /// Parameters for the design document generation process.
    /// </summary>
    public class DocumentGenerationRequest
    {
        /// <summary>The solution to document.</summary>
        public SolutionModel Solution { get; set; }

        /// <summary>Filesystem directory to store the generated documents.</summary>
        public string OutputDirectory { get; set; }

        /// <summary>Optional API key for future enhancement scenarios. Core generation is fully offline.</summary>
        public string ApiKey { get; set; }

        /// <summary>Optional rendered diagram images used when exporting visual documents.</summary>
        public List<DocumentDiagramAsset> DiagramAssets { get; set; } = new List<DocumentDiagramAsset>();

        /// <summary>Selected document type to generate.</summary>
        public DocumentType DocumentType { get; set; } = DocumentType.Readme;

        /// <summary>Desired format for the documents.</summary>
        public DocumentFormat Format { get; set; } = DocumentFormat.Markdown;
    }
}
