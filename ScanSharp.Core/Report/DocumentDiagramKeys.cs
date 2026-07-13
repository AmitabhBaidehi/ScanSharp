using System;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Stable keys used to connect generated document sections with rendered diagram assets.
    /// </summary>
    public static class DocumentDiagramKeys
    {
        public const string ReadmeArchitecture = "readme.architecture";
        public const string ReadmeFlow = "readme.flow";
        public const string HldArchitecture = "hld.architecture";
        public const string HldFlow = "hld.flow";

        public static string BuildLldProjectKey(string projectName)
        {
            if (string.IsNullOrWhiteSpace(projectName))
            {
                return "lld.project";
            }

            return "lld." + projectName.Trim().Replace(" ", "-").Replace(".", "-").ToLowerInvariant();
        }
    }
}
