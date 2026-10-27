using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Scanner
{
    /// <summary>
    /// Contract for the independent SharePoint 2016 to SharePoint Subscription Edition (SE)
    /// Migration Analysis Scanner engine.
    /// </summary>
    public interface ISPMigrationScanner
    {
        /// <summary>
        /// Scans a target SharePoint solution folder or unpacked WSP package directory.
        /// </summary>
        /// <param name="targetPath">Path to folder or .wsp package file.</param>
        /// <param name="progress">Progress indicator.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns><see cref="SPMigrationAnalysisResult"/> containing readiness grade, issues, and effort hours.</returns>
        Task<SPMigrationAnalysisResult> ScanSharePointSolutionAsync(
            string targetPath,
            IProgress<ScanProgressReport> progress = null,
            CancellationToken cancellationToken = default);
    }
}
