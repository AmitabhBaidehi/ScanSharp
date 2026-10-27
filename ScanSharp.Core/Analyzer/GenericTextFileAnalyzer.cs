using ScanSharp.Core.Models;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Analyzer
{
    /// <summary>
    /// Generic text file analyzer for reading XML, PowerShell (.ps1), JSON, SQL, and HTML files
    /// and constructing a FileContext for rule evaluation.
    /// </summary>
    public class GenericTextFileAnalyzer : IFileAnalyzer
    {
        private readonly string _fileType;

        public GenericTextFileAnalyzer(string fileType)
        {
            _fileType = fileType ?? "txt";
        }

        public string FileType => _fileType;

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
                FilePath    = filePath,
                FileName    = Path.GetFileName(filePath),
                ProjectName = projectName ?? string.Empty,
                FileType    = _fileType,
                RawContent  = raw,
                Lines       = lines
            };
        }
    }
}
