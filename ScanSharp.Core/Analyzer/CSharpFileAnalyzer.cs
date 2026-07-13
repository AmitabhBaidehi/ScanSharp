using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Analyzer
{
    /// <summary>
    /// Builds a <see cref="FileContext"/> for C# source files by reading the file,
    /// parsing it with Roslyn to produce a <see cref="SyntaxTree"/>, and optionally
    /// creating a <see cref="SemanticModel"/> via a standalone Roslyn compilation.
    /// Gracefully handles parse failures — the context is still returned with
    /// SyntaxTree=null so text-based rules can still run.
    /// </summary>
    public class CSharpFileAnalyzer : IFileAnalyzer
    {
        /// <inheritdoc/>
        public string FileType => FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public async Task<FileContext> BuildContextAsync(
            string filePath,
            string projectName,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path must not be empty.", nameof(filePath));

            cancellationToken.ThrowIfCancellationRequested();

            string raw;
            try
            {
                raw = await Task.Run(() => File.ReadAllText(filePath), cancellationToken);
            }
            catch (Exception ex)
            {
                throw new IOException($"Cannot read file '{filePath}': {ex.Message}", ex);
            }

            var lines = raw.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);

            SyntaxTree    syntaxTree    = null;
            SemanticModel semanticModel = null;

            try
            {
                syntaxTree = CSharpSyntaxTree.ParseText(
                    raw,
                    new CSharpParseOptions(LanguageVersion.Latest),
                    path: filePath,
                    cancellationToken: cancellationToken);

                // Build a minimal standalone compilation for semantic analysis.
                // This won't resolve cross-project symbols but supports local
                // variable, method, and type resolution — sufficient for our rules.
                var compilation = CSharpCompilation.Create(
                    assemblyName: Path.GetFileNameWithoutExtension(filePath),
                    syntaxTrees:  new SyntaxTree[] { syntaxTree },
                    references:   RoslynReferenceProvider.GetBasicReferences(),
                    options:      new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

                semanticModel = compilation.GetSemanticModel(syntaxTree);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[CSharpFileAnalyzer] Roslyn parse failed for {filePath}: {ex.Message}");
                // syntaxTree and semanticModel remain null — rules must handle this
            }

            // Determine a more precise file type for code-behind files
            var fileName = Path.GetFileName(filePath);
            var fileType = FileTypeTokens.CSharp;

            return new FileContext
            {
                FilePath      = filePath,
                FileName      = fileName,
                ProjectName   = projectName,
                FileType      = fileType,
                RawContent    = raw,
                Lines         = lines,
                SyntaxTree    = syntaxTree,
                SemanticModel = semanticModel
            };
        }
    }
}
