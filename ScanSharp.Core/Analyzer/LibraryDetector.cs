using ScanSharp.Core.Models;
using System;
using System.IO;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Analyzer
{
    /// <summary>
    /// Classification confidence for third-party / vendor libraries.
    /// </summary>
    public enum LibraryConfidence
    {
        None = 0,
        Low = 1,
        Medium = 2,
        High = 3
    }

    /// <summary>
    /// Result metadata from library detection analysis.
    /// </summary>
    public class LibraryDetectionResult
    {
        public bool IsThirdParty { get; set; }
        public LibraryConfidence Confidence { get; set; } = LibraryConfidence.None;
        public string LibraryName { get; set; } = string.Empty;
        public string DetectionReason { get; set; } = string.Empty;
        public int ConfidenceScore { get; set; }
    }

    /// <summary>
    /// Multi-signal, confidence-based detector for third-party and vendor frontend libraries.
    /// Prevents internal polyfills and browser compatibility code inside vendor libraries
    /// (such as jQuery XMLDOM ActiveXObject) from generating false positive application findings.
    /// </summary>
    public static class LibraryDetector
    {
        private static readonly Regex VendorHeaderRegex = new Regex(
            @"(?i)(/\*![\s\S]*?(jQuery|Bootstrap|Moment|AngularJS|knockout|requirejs|lodash|underscore|Modernizr|SPServices|DataTables|Select2|SumoSelect)|" +
            @"\b(Copyright\s+(?:\(c\)\s*)?(?:\d{4}\s*-\s*\d{4}|\d{4})?\s*(?:jQuery\s+Foundation|Twitter,\s*Inc\.|The\s+Dojo\s+Foundation|Google\s+Inc|Microsoft\s+Corporation|Facebook,\s*Inc|OpenJS\s+Foundation|Marc\s+Anderson|John\s+Resig)|\(c\)\s*(?:jQuery\s+Foundation|Twitter|Microsoft|Google))|" +
            @"@license\s*(?:MIT|Apache|BSD|GPL|LGPL))",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex KnownLibraryCodeSignatureRegex = new Regex(
            @"(?i)(\bjQuery(?:\.fn)?\.jquery\b|\bfn:\s*\{\s*jquery\b|\bjQuery\.extend\s*\(|\bBootstrap's JavaScript requires jQuery\b|\bangular\.module\s*\(|\bko\.exportSymbol\s*\(|\btypeof define\s*===?\s*['""]function['""]\s*&&\s*define\.amd\b|\b(?:XMLHTTP|ActiveXObject\s*\(\s*['""]Microsoft\.XMLHTTP['""]|XMLDOM))",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex StandardVendorFileNameRegex = new Regex(
            @"(?i)^(jquery|angular|bootstrap|moment|knockout|require|lodash|underscore|modernizr|spservices|table2excel|sumoselect|select2|datatables|jszip|filesaver)([-._\w\d]+)?(\.min)?\.js$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// Analyzes a file context using multiple independent signals to determine if it is a third-party library.
        /// </summary>
        public static LibraryDetectionResult Detect(FileContext context)
        {
            if (context == null)
            {
                return new LibraryDetectionResult();
            }

            int score = 0;
            string detectedName = string.Empty;
            string reasons = string.Empty;

            string fileName = context.FileName ?? Path.GetFileName(context.FilePath ?? string.Empty);
            string filePath = context.FilePath ?? string.Empty;
            string content = context.RawContent ?? string.Empty;

            // Signal 1: Header / License block in first 3,000 characters (Highest weight: 50 pts)
            string headerBlock = content.Length > 3000 ? content.Substring(0, 3000) : content;
            var headerMatch = VendorHeaderRegex.Match(headerBlock);
            if (headerMatch.Success)
            {
                score += 50;
                detectedName = ExtractLibraryNameFromHeader(headerMatch.Value);
                reasons += $"[Header signature: {headerMatch.Value.Trim().Split('\n')[0]}] ";
            }

            // Signal 2: Internal code signatures (Weight: 35 pts)
            if (KnownLibraryCodeSignatureRegex.IsMatch(content))
            {
                score += 35;
                if (string.IsNullOrEmpty(detectedName))
                {
                    detectedName = "Known JavaScript Library";
                }
                reasons += "[Known vendor internal API signature] ";
            }

            // Signal 3: Vendor file naming pattern (Weight: 25 pts)
            if (StandardVendorFileNameRegex.IsMatch(fileName))
            {
                score += 25;
                if (string.IsNullOrEmpty(detectedName))
                {
                    detectedName = fileName;
                }
                reasons += $"[Standard vendor filename: {fileName}] ";
            }

            // Signal 4: Vendor / package path structure (Weight: 20 pts)
            string normalizedPath = filePath.Replace('/', '\\');
            if (normalizedPath.IndexOf(@"\node_modules\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normalizedPath.IndexOf(@"\bower_components\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normalizedPath.IndexOf(@"\packages\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normalizedPath.IndexOf(@"\vendor\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normalizedPath.IndexOf(@"\libs\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normalizedPath.IndexOf(@"\3rdparty\", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                score += 20;
                reasons += "[Located in vendor/package directory] ";
            }

            // Confidence threshold evaluation:
            // High: Requires multiple corroborating signals (score >= 50)
            // Medium: Requires at least 2 weaker signals or 1 strong code signature (score >= 35)
            // Low: Single weak signal (score >= 20)
            LibraryConfidence confidence;
            if (score >= 50)
            {
                confidence = LibraryConfidence.High;
            }
            else if (score >= 35)
            {
                confidence = LibraryConfidence.Medium;
            }
            else if (score >= 20)
            {
                confidence = LibraryConfidence.Low;
            }
            else
            {
                confidence = LibraryConfidence.None;
            }

            return new LibraryDetectionResult
            {
                IsThirdParty = confidence >= LibraryConfidence.Medium,
                Confidence = confidence,
                LibraryName = detectedName,
                DetectionReason = reasons.Trim(),
                ConfidenceScore = score
            };
        }

        /// <summary>
        /// Checks whether the file is a third-party library with High confidence.
        /// </summary>
        public static bool IsThirdPartyLibrary(FileContext context, LibraryConfidence minConfidence = LibraryConfidence.High)
        {
            var result = Detect(context);
            return result.Confidence >= minConfidence;
        }

        private static string ExtractLibraryNameFromHeader(string headerText)
        {
            if (headerText.IndexOf("jQuery", StringComparison.OrdinalIgnoreCase) >= 0) return "jQuery";
            if (headerText.IndexOf("Bootstrap", StringComparison.OrdinalIgnoreCase) >= 0) return "Bootstrap";
            if (headerText.IndexOf("Moment", StringComparison.OrdinalIgnoreCase) >= 0) return "Moment.js";
            if (headerText.IndexOf("AngularJS", StringComparison.OrdinalIgnoreCase) >= 0) return "AngularJS";
            if (headerText.IndexOf("Knockout", StringComparison.OrdinalIgnoreCase) >= 0) return "Knockout.js";
            if (headerText.IndexOf("RequireJS", StringComparison.OrdinalIgnoreCase) >= 0) return "RequireJS";
            if (headerText.IndexOf("SPServices", StringComparison.OrdinalIgnoreCase) >= 0) return "SPServices";
            return "Vendor Library";
        }
    }
}
