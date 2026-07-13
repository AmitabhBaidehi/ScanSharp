using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.UI.Services
{
    public sealed class DocumentDiagramRenderService : IDocumentDiagramRenderService
    {
        private static readonly TimeSpan RenderTimeout = TimeSpan.FromSeconds(30);
        private static readonly Regex ViewBoxRegex = new Regex("viewBox\\s*=\\s*\"(?<x>-?[0-9.]+)\\s+(?<y>-?[0-9.]+)\\s+(?<width>[0-9.]+)\\s+(?<height>[0-9.]+)\"", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private readonly object _syncRoot = new object();
        private string _toolDirectory;
        private bool _toolDirectoryResolved;

        public async Task<string> RenderSvgAsync(string title, string mermaidText, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(mermaidText))
            {
                throw new ArgumentException("Mermaid text is required.", nameof(mermaidText));
            }

            var toolDirectory = ResolveToolDirectory();
            var inputPath = Path.Combine(Path.GetTempPath(), "scansharp-diagram-" + Guid.NewGuid().ToString("N") + ".mmd");
            var outputPath = Path.Combine(Path.GetTempPath(), "scansharp-diagram-" + Guid.NewGuid().ToString("N") + ".svg");

            try
            {
                File.WriteAllText(inputPath, mermaidText, new UTF8Encoding(false));

                using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    linkedCts.CancelAfter(RenderTimeout);
                    await RunMermaidCliAsync(toolDirectory, inputPath, outputPath, linkedCts.Token).ConfigureAwait(false);
                }

                if (!File.Exists(outputPath))
                {
                    throw new InvalidOperationException("Diagram renderer did not create an SVG file.");
                }

                var svg = File.ReadAllText(outputPath);
                return NormalizeSvg(svg, title);
            }
            finally
            {
                SafeDelete(inputPath);
                SafeDelete(outputPath);
            }
        }

        public string BuildFallbackSvg(string title, string mermaidText, string reason)
        {
            var safeTitle = EscapeXml(string.IsNullOrWhiteSpace(title) ? "Architecture Diagram" : title);
            var safeReason = EscapeXml(string.IsNullOrWhiteSpace(reason) ? "Diagram rendering failed." : reason);
            var safeSnippet = EscapeXml(BuildSnippet(mermaidText));

            return string.Join(
                "\n",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>",
                "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"2000\" height=\"1100\" viewBox=\"0 0 2000 1100\">",
                "  <rect width=\"2000\" height=\"1100\" fill=\"#F8FAFC\" />",
                "  <rect x=\"70\" y=\"70\" width=\"1860\" height=\"960\" rx=\"28\" fill=\"#FFFFFF\" stroke=\"#CBD5E1\" stroke-width=\"4\" />",
                "  <text x=\"120\" y=\"170\" fill=\"#0F172A\" font-family=\"Segoe UI, Arial\" font-size=\"48\" font-weight=\"700\">" + safeTitle + "</text>",
                "  <text x=\"120\" y=\"250\" fill=\"#0F766E\" font-family=\"Segoe UI, Arial\" font-size=\"28\">Diagram export fallback</text>",
                "  <text x=\"120\" y=\"330\" fill=\"#334155\" font-family=\"Segoe UI, Arial\" font-size=\"30\">" + safeReason + "</text>",
                "  <rect x=\"120\" y=\"390\" width=\"1760\" height=\"560\" rx=\"18\" fill=\"#F8FAFC\" stroke=\"#E2E8F0\" stroke-width=\"2\" />",
                "  <text x=\"150\" y=\"450\" fill=\"#475569\" font-family=\"Consolas, Courier New\" font-size=\"24\">Mermaid source snapshot</text>",
                "  <text x=\"150\" y=\"510\" fill=\"#0F172A\" font-family=\"Consolas, Courier New\" font-size=\"24\" xml:space=\"preserve\">" + safeSnippet + "</text>",
                "</svg>");
        }

        private async Task RunMermaidCliAsync(string toolDirectory, string inputPath, string outputPath, CancellationToken cancellationToken)
        {
            var cliPath = Path.Combine(toolDirectory, "node_modules", ".bin", "mmdc.cmd");
            var configPath = Path.Combine(toolDirectory, "mermaid-config.json");
            if (!File.Exists(cliPath))
            {
                throw new FileNotFoundException("Mermaid CLI was not found.", cliPath);
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c \"\"" + cliPath + "\" -i \"" + inputPath + "\" -o \"" + outputPath + "\" -t neutral -b white -c \"" + configPath + "\"\"",
                WorkingDirectory = toolDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true })
            {
                if (!process.Start())
                {
                    throw new InvalidOperationException("Diagram renderer process did not start.");
                }

                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();
                var waitTask = WaitForExitAsync(process);
                var completedTask = await Task.WhenAny(waitTask, Task.Delay(Timeout.Infinite, cancellationToken)).ConfigureAwait(false);

                if (completedTask != waitTask)
                {
                    TryKill(process);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                await waitTask.ConfigureAwait(false);
                var stdout = await outputTask.ConfigureAwait(false);
                var stderr = await errorTask.ConfigureAwait(false);

                if (process.ExitCode != 0)
                {
                    var details = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
                    throw new InvalidOperationException("Diagram renderer failed: " + details.Trim());
                }
            }
        }

        private string ResolveToolDirectory()
        {
            lock (_syncRoot)
            {
                if (_toolDirectoryResolved)
                {
                    return _toolDirectory;
                }

                var candidates = BuildCandidateDirectories()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

                _toolDirectory = candidates.FirstOrDefault(directory => File.Exists(Path.Combine(directory, "mermaid-config.json")));
                if (string.IsNullOrWhiteSpace(_toolDirectory))
                {
                    _toolDirectory = FindToolDirectoryByProbe();
                }
                _toolDirectoryResolved = true;

                if (string.IsNullOrWhiteSpace(_toolDirectory))
                {
                    throw new DirectoryNotFoundException("The local Mermaid CLI renderer was not found under tools\\diagram-renderer.");
                }

                return _toolDirectory;
            }
        }

        private static string[] BuildCandidateDirectories()
        {
            var roots = new[]
            {
                AppDomain.CurrentDomain.BaseDirectory,
                Environment.CurrentDirectory
            }
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

            var candidates = roots
                .SelectMany(root => EnumerateAncestors(root)
                    .Select(directory => Path.Combine(directory, "tools", "diagram-renderer")))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return candidates;
        }

        private static string FindToolDirectoryByProbe()
        {
            var probes = new[]
            {
                Environment.CurrentDirectory,
                AppDomain.CurrentDomain.BaseDirectory
            }
            .Where(path => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase);

            foreach (var probe in probes)
            {
                var matches = Directory.GetFiles(probe, "mermaid-config.json", SearchOption.AllDirectories)
                    .Select(Path.GetDirectoryName)
                    .Where(path => !string.IsNullOrWhiteSpace(path) && string.Equals(new DirectoryInfo(path).Name, "diagram-renderer", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (matches.Count > 0)
                {
                    return matches[0];
                }
            }

            return null;
        }

        private static string NormalizeSvg(string svg, string title)
        {
            if (string.IsNullOrWhiteSpace(svg))
            {
                throw new InvalidOperationException("Diagram renderer returned empty SVG markup.");
            }

            var normalized = svg.Replace("width=\"100%\"", string.Empty)
                .Replace("style=\"max-width: 100%;", "style=\"")
                .Replace("style=\"max-width: none;", "style=\"");

            var viewBoxMatch = ViewBoxRegex.Match(normalized);
            var width = 2000d;
            var height = 1100d;
            if (viewBoxMatch.Success)
            {
                double parsedWidth;
                double parsedHeight;
                if (double.TryParse(viewBoxMatch.Groups["width"].Value, out parsedWidth) && parsedWidth > 0)
                {
                    width = parsedWidth;
                }

                if (double.TryParse(viewBoxMatch.Groups["height"].Value, out parsedHeight) && parsedHeight > 0)
                {
                    height = parsedHeight;
                }
            }

            if (!normalized.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase))
            {
                normalized = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + normalized;
            }

            if (normalized.IndexOf("<title>", StringComparison.OrdinalIgnoreCase) < 0)
            {
                normalized = Regex.Replace(
                    normalized,
                    "<svg([^>]*)>",
                    "<svg$1><title>" + EscapeXml(title ?? "Architecture Diagram") + "</title>",
                    RegexOptions.IgnoreCase,
                    TimeSpan.FromSeconds(1));
            }

            normalized = Regex.Replace(
                normalized,
                "<foreignObject[^>]*>.*?(?:<p>(?<text>.*?)</p>|<span[^>]*>(?<spanText>.*?)</span>).*?</foreignObject>",
                match => BuildSvgTextLabel(match.Groups["text"].Success ? match.Groups["text"].Value : match.Groups["spanText"].Value),
                RegexOptions.IgnoreCase | RegexOptions.Singleline,
                TimeSpan.FromSeconds(2));

            normalized = Regex.Replace(normalized, "<foreignObject[^>]*>.*?</foreignObject>", string.Empty, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            normalized = Regex.Replace(normalized, "<marker[^>]*>.*?</marker>", string.Empty, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            normalized = Regex.Replace(normalized, "\\smarker-(?:start|mid|end)=\"[^\"]*\"", string.Empty, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            normalized = Regex.Replace(
                normalized,
                "<svg(?<attributes>[^>]*)>",
                match => RewriteSvgTag(match.Value, width, height),
                RegexOptions.IgnoreCase,
                TimeSpan.FromSeconds(1));

            return normalized;
        }

        private static string BuildSnippet(string mermaidText)
        {
            var text = mermaidText ?? string.Empty;
            var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).Take(12).ToArray();
            var snippet = string.Join("&#10;", lines);
            return snippet.Length > 1400 ? snippet.Substring(0, 1400) + "..." : snippet;
        }

        private static string EscapeXml(string value)
        {
            return SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;
        }

        private static string BuildSvgTextLabel(string rawText)
        {
            var label = WebUtility.HtmlDecode(Regex.Replace(rawText ?? string.Empty, "<.*?>", string.Empty)).Trim();
            if (string.IsNullOrWhiteSpace(label))
            {
                return "<text text-anchor=\"middle\" font-size=\"16\"><tspan x=\"0\" y=\"16\"></tspan></text>";
            }

            return "<text text-anchor=\"middle\" font-size=\"16\" fill=\"#0F172A\"><tspan x=\"0\" y=\"16\">" + EscapeXml(label) + "</tspan></text>";
        }

        private static string RewriteSvgTag(string svgTag, double width, double height)
        {
            var rewritten = Regex.Replace(svgTag, "width\\s*=\\s*\"[^\"]*\"", string.Empty, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            rewritten = Regex.Replace(rewritten, "height\\s*=\\s*\"[^\"]*\"", string.Empty, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            rewritten = Regex.Replace(rewritten, "style\\s*=\\s*\"[^\"]*\"", string.Empty, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            rewritten = rewritten.TrimEnd('>');
            return rewritten + " width=\"" + width.ToString("0.##") + "\" height=\"" + height.ToString("0.##") + "\" style=\"background:#FFFFFF;max-width:none;\">";
        }

        private static Task WaitForExitAsync(Process process)
        {
            var tcs = new TaskCompletionSource<bool>();
            process.Exited += (sender, args) => tcs.TrySetResult(true);
            if (process.HasExited)
            {
                tcs.TrySetResult(true);
            }

            return tcs.Task;
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch
            {
            }
        }

        private static void SafeDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        private static System.Collections.Generic.IEnumerable<string> EnumerateAncestors(string startPath)
        {
            var current = new DirectoryInfo(startPath);
            while (current != null)
            {
                yield return current.FullName;
                current = current.Parent;
            }
        }
    }
}
