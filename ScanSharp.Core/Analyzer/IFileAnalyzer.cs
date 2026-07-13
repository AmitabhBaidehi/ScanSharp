using ScanSharp.Core.Models;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Analyzer
{
    /// <summary>
    /// Contract for file-type specific analyzers that build a populated
    /// <see cref="FileContext"/> from a file on disk.
    /// Each implementation handles one or more related file types and
    /// is responsible for reading the file, parsing it as appropriate
    /// (Roslyn for .cs, raw text for others), and returning a context
    /// ready for rule execution.
    /// </summary>
    public interface IFileAnalyzer
    {
        /// <summary>
        /// Gets the canonical file type token this analyzer handles.
        /// Must match a value in <see cref="Scanner.FileTypeTokens"/>.
        /// </summary>
        string FileType { get; }

        /// <summary>
        /// Reads the file at <paramref name="filePath"/>, parses it as required,
        /// and returns a fully populated <see cref="FileContext"/>.
        /// </summary>
        /// <param name="filePath">Absolute path to the file to analyze.</param>
        /// <param name="projectName">The owning project name, stored in the context.</param>
        /// <param name="cancellationToken">Token for cooperative cancellation.</param>
        /// <returns>
        /// A <see cref="FileContext"/> with RawContent, Lines, FileType, and any
        /// Roslyn artifacts populated.
        /// </returns>
        Task<FileContext> BuildContextAsync(
            string filePath,
            string projectName,
            CancellationToken cancellationToken = default);
    }
}
