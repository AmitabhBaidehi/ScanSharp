namespace ScanSharp.UI.Services
{
    public interface IDiagramRenderingService
    {
        string AssetHostName { get; }

        string GetAssetRootDirectory();

        string LoadHostHtml();

        string BuildRenderScript(string title, string mermaidText, bool isDarkTheme, double zoom);

        string BuildZoomScript(double zoom);

        string BuildThemeScript(bool isDarkTheme);

        string BuildSvgExtractionScript();

        string BuildPngExtractionScript(double scale);
    }
}
