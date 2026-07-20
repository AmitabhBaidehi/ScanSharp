using System;
using System.IO;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Contract for managing interactive tutorial first-run configuration.
    /// </summary>
    public interface ITutorialSettingsService
    {
        /// <summary>
        /// Checks if the user has already completed or skipped the welcome tour.
        /// </summary>
        bool HasSeenTour(string appDataPath);

        /// <summary>
        /// Saves that the user has completed or skipped the welcome tour.
        /// </summary>
        void MarkTourAsSeen(string appDataPath);
    }

    /// <summary>
    /// Service managing saved onboarding tour status settings on local disk.
    /// </summary>
    public class TutorialSettingsService : ITutorialSettingsService
    {
        private const string FileName = "tutorial_status.json";

        /// <inheritdoc />
        public bool HasSeenTour(string appDataPath)
        {
            if (string.IsNullOrEmpty(appDataPath))
                return false;

            try
            {
                var filePath = Path.Combine(appDataPath, FileName);
                if (File.Exists(filePath))
                {
                    var content = File.ReadAllText(filePath);
                    return content.Contains("\"hasSeen\":true");
                }
            }
            catch (Exception)
            {
                // Fail-safe default to false
            }
            return false;
        }

        /// <inheritdoc />
        public void MarkTourAsSeen(string appDataPath)
        {
            if (string.IsNullOrEmpty(appDataPath))
                return;

            try
            {
                if (!Directory.Exists(appDataPath))
                {
                    Directory.CreateDirectory(appDataPath);
                }
                var filePath = Path.Combine(appDataPath, FileName);
                File.WriteAllText(filePath, "{\"hasSeen\":true}");
            }
            catch (Exception)
            {
                // Fail-safe
            }
        }
    }
}
