using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace ScanSharp.Core.Analyzer
{
    /// <summary>
    /// Provides a minimal set of MetadataReferences for standalone Roslyn compilations.
    /// These references allow the SemanticModel to resolve basic .NET types (object,
    /// string, List, etc.) without needing the full SDK or project references.
    /// </summary>
    internal static class RoslynReferenceProvider
    {
        private static readonly Lazy<IReadOnlyList<MetadataReference>> _references =
            new Lazy<IReadOnlyList<MetadataReference>>(BuildReferences);

        /// <summary>
        /// Gets the cached list of basic MetadataReferences required for standalone compilation.
        /// </summary>
        /// <returns>A read-only list of metadata references.</returns>
        public static IReadOnlyList<MetadataReference> GetBasicReferences()
            => _references.Value;

        private static IReadOnlyList<MetadataReference> BuildReferences()
        {
            var refs = new List<MetadataReference>();

            // Locate the runtime directory for framework assemblies
            var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location) ?? string.Empty;

            // Core runtime assemblies needed for most code patterns we analyze
            var neededAssemblies = new[]
            {
                "System.Private.CoreLib.dll",
                "System.Runtime.dll",
                "System.Console.dll",
                "System.Collections.dll",
                "System.Linq.dll",
                "System.IO.dll",
                "System.Text.RegularExpressions.dll",
                "System.Threading.dll",
                "System.Net.Http.dll",
                "netstandard.dll"
            };

            foreach (var asm in neededAssemblies)
            {
                var fullPath = Path.Combine(runtimeDir, asm);
                if (File.Exists(fullPath))
                    refs.Add(MetadataReference.CreateFromFile(fullPath));
            }

            // Always add the currently executing assembly's runtime reference
            var currentRuntime = typeof(object).Assembly.Location;
            if (!string.IsNullOrEmpty(currentRuntime) && File.Exists(currentRuntime))
                refs.Add(MetadataReference.CreateFromFile(currentRuntime));

            return refs.AsReadOnly();
        }
    }
}
