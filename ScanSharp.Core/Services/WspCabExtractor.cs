using System;
using System.IO;
using WixToolset.Dtf.Compression.Cab;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Service for unpacking SharePoint .wsp (Microsoft Cabinet archive) solution packages
    /// into target temporary directories for static code and asset analysis.
    /// Uses WixToolset.Dtf.Compression.Cab for fully managed CAB extraction.
    /// </summary>
    public class WspCabExtractor
    {
        /// <summary>
        /// Extracts all files from a SharePoint .wsp cabinet package to the target directory.
        /// </summary>
        /// <param name="wspFilePath">Path to the .wsp solution file.</param>
        /// <param name="targetExtractDirectory">Directory where files will be unpacked.</param>
        /// <returns>True if extraction succeeded; otherwise false.</returns>
        public bool ExtractWsp(string wspFilePath, string targetExtractDirectory)
        {
            if (string.IsNullOrWhiteSpace(wspFilePath) || !File.Exists(wspFilePath))
                throw new FileNotFoundException($"SharePoint WSP solution file not found: {wspFilePath}");

            if (string.IsNullOrWhiteSpace(targetExtractDirectory))
                throw new ArgumentException("Target extraction directory path cannot be null or empty.", nameof(targetExtractDirectory));

            try
            {
                if (!Directory.Exists(targetExtractDirectory))
                {
                    Directory.CreateDirectory(targetExtractDirectory);
                }

                var cabInfo = new CabInfo(wspFilePath);
                cabInfo.Unpack(targetExtractDirectory);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[WspCabExtractor] Error unpacking {wspFilePath}: {ex.Message}");
                return false;
            }
        }
    }
}
