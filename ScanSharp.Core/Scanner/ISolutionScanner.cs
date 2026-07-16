using ScanSharp.Core.Models;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Scanner
{
    /// <summary>
    /// Contract for solution scanner implementations.
    /// The scanner is responsible for discovering all projects and files
    /// within a root path, then orchestrating the full analysis pipeline.
    /// </summary>
    public interface ISolutionScanner
    {
        /// <summary>
        /// Discovers all projects and files within the root path and builds
        /// a SolutionModel without executing any rules.
        /// Use this for pre-scan summary display.
        /// </summary>
        /// <param name="rootPath">The root folder or .sln file path to scan.</param>
        /// <param name="cancellationToken">Token for cooperative cancellation.</param>
        /// <returns>A SolutionModel containing all discovered projects and files.</returns>
        Task<SolutionModel> ScanFolderAsync(string rootPath, CancellationToken cancellationToken = default);

        /// <summary>
        /// Performs a full scan of the provided solution model — analyzing every file
        /// against all enabled rules and aggregating the results.
        /// </summary>
        /// <param name="solution">The solution model populated by ScanFolderAsync.</param>
        /// <param name="progress">Optional progress reporter for real-time UI updates.</param>
        /// <param name="cancellationToken">Token for cooperative cancellation.</param>
        /// <returns>The complete ScanResult including all issues, errors, summary and score.</returns>
        Task<ScanResult> ScanAsync(
            SolutionModel solution,
            IProgress<ScanProgressReport> progress,
            CancellationToken cancellationToken = default,
            bool enableDuplicateDetection = true);
    }

    /// <summary>
    /// Carries real-time progress data emitted during scanning for display in the UI.
    /// </summary>
    public class ScanProgressReport
    {
        /// <summary>Gets or sets the name of the project currently being scanned.</summary>
        public string CurrentProject { get; set; } = string.Empty;

        /// <summary>Gets or sets the name of the file currently being analyzed.</summary>
        public string CurrentFile { get; set; } = string.Empty;

        /// <summary>Gets or sets how many files have been processed so far.</summary>
        public int FilesScanned { get; set; }

        /// <summary>Gets or sets the total number of files to be scanned.</summary>
        public int TotalFiles { get; set; }

        /// <summary>Gets or sets how many issues have been detected so far.</summary>
        public int IssuesDetected { get; set; }
    }
}
