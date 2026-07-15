using Microsoft.CodeAnalysis;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Holds all data needed to analyze a single file — raw content, parsed lines,
    /// and optional Roslyn artifacts for C# files. Non-C# files have null SyntaxTree
    /// and SemanticModel.
    /// </summary>
    public class FileContext
    {
        /// <summary>Gets or sets the absolute path to the file on disk.</summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>Gets or sets the file name with extension (no directory).</summary>
        public string FileName { get; set; } = string.Empty;

        /// <summary>Gets or sets the name of the project that owns this file.</summary>
        public string ProjectName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the canonical file type token used by rules.
        /// Valid values: "cs", "aspx", "js", "css", "config", "xml".
        /// </summary>
        public string FileType { get; set; } = string.Empty;

        /// <summary>Gets or sets the complete raw text content of the file.</summary>
        public string RawContent { get; set; } = string.Empty;
        /// <summary>Shortcut for RawContent for consistent naming with solution/project models.</summary>
        public string Content => RawContent;

        /// <summary>Gets or sets the file content split into individual lines (1-indexed via offset).</summary>
        public string[] Lines { get; set; } = new string[0];

        /// <summary>
        /// Gets or sets the Roslyn SyntaxTree for C# files.
        /// Null for non-C# file types.
        /// </summary>
        public SyntaxTree SyntaxTree { get; set; }

        /// <summary>
        /// Gets or sets the Roslyn SemanticModel for C# files.
        /// Null for non-C# file types or when semantic analysis is unavailable.
        /// </summary>
        public SemanticModel SemanticModel { get; set; }

        /// <summary>Gets or sets the rules suppressed for this file via glob config.</summary>
        public System.Collections.Generic.HashSet<string> SuppressedRules { get; set; } = new System.Collections.Generic.HashSet<string>();
    }
}
