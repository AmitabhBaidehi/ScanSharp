using Newtonsoft.Json;
using System;
using System.Globalization;
using System.IO;

namespace ScanSharp.UI.Services
{
    public class DiagramRenderingService : IDiagramRenderingService
    {
        public string AssetHostName => "appassets.scansharp.local";

        public string GetAssetRootDirectory()
        {
            return AppDomain.CurrentDomain.BaseDirectory;
        }

        public string LoadHostHtml()
        {
            var templatePath = Path.Combine(GetAssetRootDirectory(), "Resources", "Diagram", "diagram-host.html");
            if (!File.Exists(templatePath))
            {
                throw new FileNotFoundException("Diagram host template was not found.", templatePath);
            }

            return File.ReadAllText(templatePath)
                .Replace("__MERMAID_SCRIPT_URI__", "https://" + AssetHostName + "/Resources/Diagram/mermaid.min.js");
        }

        public string BuildRenderScript(string title, string mermaidText, bool isDarkTheme, double zoom)
        {
            var payload = new
            {
                title = title ?? string.Empty,
                mermaidText = mermaidText ?? string.Empty,
                isDarkTheme,
                zoom = zoom
            };

            return "window.scanSharp.render(" + JsonConvert.SerializeObject(payload) + ")";
        }

        public string BuildZoomScript(double zoom)
        {
            return "window.scanSharp.applyZoom(" + zoom.ToString("0.00", CultureInfo.InvariantCulture) + ");";
        }

        public string BuildThemeScript(bool isDarkTheme)
        {
            return "window.scanSharp.setTheme(" + (isDarkTheme ? "true" : "false") + ");";
        }

        public string BuildSvgExtractionScript()
        {
            return "window.scanSharp.getSvg()";
        }

        public string BuildPngExtractionScript(double scale)
        {
            return "window.scanSharp.getPng(" + scale.ToString("0.00", CultureInfo.InvariantCulture) + ")";
        }
    }
}
