using ScanSharp.Core.Models;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Extracts design metadata from a scanned solution using Roslyn.
    /// </summary>
    public interface IDesignExtractorService
    {
        Task<SolutionDesignModel> ExtractAsync(SolutionModel solution, CancellationToken cancellationToken = default(CancellationToken));
    }
}
