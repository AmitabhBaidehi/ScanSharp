using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Implementation of IConnectivityService that pings a well-known endpoint 
    /// or checks for specific service availability (like Claude AI).
    /// </summary>
    public class ConnectivityService : IConnectivityService, IDisposable
    {
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        private DateTime _lastCheckTime = DateTime.MinValue;
        private bool _lastResult = false;
        private readonly object _lock = new object();

        /// <summary>
        /// Checks if the internet is available. Uses a 30-second cache to avoid
        /// redundant network calls during a single document generation run.
        /// </summary>
        public async Task<bool> IsInternetAvailableAsync()
        {
            lock (_lock)
            {
                if ((DateTime.Now - _lastCheckTime).TotalSeconds < 30)
                    return _lastResult;
            }

            try
            {
                // Ping a reliable endpoint (Google or Anthropic's status)
                var response = await _httpClient.GetAsync("https://www.google.com");
                _lastResult = response.IsSuccessStatusCode;
            }
            catch
            {
                _lastResult = false;
            }

            lock (_lock)
            {
                _lastCheckTime = DateTime.Now;
            }

            return _lastResult;
        }

        public void Dispose()
        {
            // _httpClient is static, no need to dispose here in a typical session,
            // but we implement IDisposable to be consistent with service lifecycle.
        }
    }
}
