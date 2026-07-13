using System.Threading.Tasks;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Checks for internet connectivity to determine if online services (like Claude AI) 
    /// are reachable.
    /// </summary>
    public interface IConnectivityService
    {
        /// <summary>
        /// Checks if the internet (specifically the AI endpoint) is available.
        /// </summary>
        Task<bool> IsInternetAvailableAsync();
    }
}
