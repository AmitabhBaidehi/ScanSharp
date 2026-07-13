namespace ScanSharp.UI.Services
{
    public interface IDiagramExportService
    {
        string GetSvgSavePath(string suggestedFileName);

        string GetPngSavePath(string suggestedFileName);

        void WriteSvg(string outputPath, string svgMarkup);

        void WritePng(string outputPath, string base64Png);

        void WritePngBytes(string outputPath, byte[] pngBytes);

        string DecodeScriptString(string scriptResult);
    }
}
