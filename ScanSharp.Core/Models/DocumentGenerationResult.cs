using System;
using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Encapsulates the outcome of a document generation process.
    /// </summary>
    public class DocumentGenerationResult
    {
        /// <summary>Whether all requested documents were generated successfully.</summary>
        public bool Success { get; set; }

        /// <summary>Lists all successfully created file paths.</summary>
        public List<string> GeneratedFilePaths { get; set; } = new List<string>();

        /// <summary>Captures any non-fatal errors during the generation process.</summary>
        public List<string> Errors { get; set; } = new List<string>();

        /// <summary>The total time the operation took to complete.</summary>
        public TimeSpan Duration { get; set; }

        /// <summary>Indicates if document generation fell back to offline templates.</summary>
        public bool IsOffline { get; set; }
    }
}
