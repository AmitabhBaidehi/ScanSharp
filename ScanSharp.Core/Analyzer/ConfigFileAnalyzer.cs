using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Analyzer
{
    /// <summary>
    /// Builds a <see cref="FileContext"/> for configuration files
    /// (web.config, *.config). Rules operate entirely on raw XML text
    /// via Regex patterns — no XML DOM parsing is required.
    /// </summary>
    public class ConfigFileAnalyzer : IFileAnalyzer
    {
        /// <inheritdoc/>
        public string FileType => FileTypeTokens.Config;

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
                FileType      = FileTypeTokens.Config,
                RawContent    = raw,
                Lines         = lines,
                SyntaxTree    = null,
                SemanticModel = null
            };
        }
    }
}
