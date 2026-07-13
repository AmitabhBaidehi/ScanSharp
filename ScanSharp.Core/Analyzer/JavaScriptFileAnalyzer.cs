using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Analyzer
{
    /// <summary>
    /// Builds a <see cref="FileContext"/> for JavaScript source files (.js).
    /// No AST parsing is performed — all JS rules operate on raw text via Regex
    /// and line-scan techniques.
    /// </summary>
    public class JavaScriptFileAnalyzer : IFileAnalyzer
    {
        /// <inheritdoc/>
        public string FileType => FileTypeTokens.Js;

        /// <inheritdoc/>
        public async Task<FileContext> BuildContextAsync(
            string filePath,
            string projectName,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path must not be empty.", nameof(filePath));

            cancellationToken.ThrowIfCancellationRequested();

            string raw;
            try
            {
                raw = await Task.Run(() => File.ReadAllText(filePath), cancellationToken);
            }
            catch (Exception ex)
            {
                throw new IOException($"Cannot read file '{filePath}': {ex.Message}", ex);
            }

            var lines = raw.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);

            return new FileContext
            {
                FilePath      = filePath,
                FileName      = Path.GetFileName(filePath),
                ProjectName   = projectName,
                FileType      = FileTypeTokens.Js,
                RawContent    = raw,
                Lines         = lines,
                SyntaxTree    = null,
                SemanticModel = null
            };
        }
    }
}
