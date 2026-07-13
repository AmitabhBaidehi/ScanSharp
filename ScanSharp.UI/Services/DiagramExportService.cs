using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;

namespace ScanSharp.UI.Services
{
    public class DiagramExportService : IDiagramExportService
    {
        public string GetSvgSavePath(string suggestedFileName)
        {
            return PromptForPath(suggestedFileName, "SVG Diagram|*.svg", ".svg");
        }

        public string GetPngSavePath(string suggestedFileName)
        {
            return PromptForPath(suggestedFileName, "PNG Diagram|*.png", ".png");
        }

        public void WriteSvg(string outputPath, string svgMarkup)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                throw new ArgumentException("Output path is required.", nameof(outputPath));
            }

            if (string.IsNullOrWhiteSpace(svgMarkup))
            {
                throw new ArgumentException("SVG markup is required.", nameof(svgMarkup));
            }

            File.WriteAllText(outputPath, svgMarkup);
        }

        public void WritePng(string outputPath, string base64Png)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                throw new ArgumentException("Output path is required.", nameof(outputPath));
            }

            if (string.IsNullOrWhiteSpace(base64Png))
            {
                throw new ArgumentException("PNG payload is required.", nameof(base64Png));
            }

            var normalized = NormalizeBase64Payload(base64Png);
            File.WriteAllBytes(outputPath, Convert.FromBase64String(normalized));
        }

        public void WritePngBytes(string outputPath, byte[] pngBytes)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                throw new ArgumentException("Output path is required.", nameof(outputPath));
            }

            if (pngBytes == null || pngBytes.Length == 0)
            {
                throw new ArgumentException("PNG bytes are required.", nameof(pngBytes));
            }

            File.WriteAllBytes(outputPath, pngBytes);
        }

        public string DecodeScriptString(string scriptResult)
        {
            if (string.IsNullOrWhiteSpace(scriptResult))
            {
                return string.Empty;
            }

            return DecodeToken(scriptResult.Trim(), true);
        }

        private static string DecodeToken(string value, bool allowRecursiveJson)
        {
            try
            {
                var decodedString = JsonConvert.DeserializeObject<string>(value);
                if (string.IsNullOrWhiteSpace(decodedString))
                {
                    return string.Empty;
                }

                var trimmedDecoded = decodedString.Trim();
                if (allowRecursiveJson && (trimmedDecoded.StartsWith("{") || trimmedDecoded.StartsWith("[")))
                {
                    return DecodeToken(trimmedDecoded, false);
                }

                return trimmedDecoded;
            }
            catch (JsonException)
            {
                try
                {
                    var token = JToken.Parse(value);
                    if (token.Type == JTokenType.String)
                    {
                        return token.Value<string>() ?? string.Empty;
                    }

                    var valueToken = token["value"] ?? token["result"] ?? token["data"];
                    if (valueToken != null)
                    {
                        return valueToken.Type == JTokenType.String
                            ? (valueToken.Value<string>() ?? string.Empty)
                            : valueToken.ToString(Formatting.None);
                    }
                }
                catch (JsonException)
                {
                }

                return value;
            }
        }

        private static string NormalizeBase64Payload(string payload)
        {
            var trimmed = payload.Trim();
            var commaIndex = trimmed.IndexOf(',');
            if (trimmed.StartsWith("data:image", StringComparison.OrdinalIgnoreCase) && commaIndex >= 0)
            {
                return trimmed.Substring(commaIndex + 1);
            }

            return trimmed;
        }

        private static string PromptForPath(string suggestedFileName, string filter, string extension)
        {
            var dialog = new SaveFileDialog
            {
                FileName = suggestedFileName,
                DefaultExt = extension,
                Filter = filter,
                AddExtension = true,
                OverwritePrompt = true
            };

            return dialog.ShowDialog() == true ? dialog.FileName : string.Empty;
        }
    }
}
