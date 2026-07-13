using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Produces architecture and portfolio insights for a scanned codebase.
    /// </summary>
    public class CodebaseInsightsService : ICodebaseInsightsService
    {
        public CodebaseInsightsModel Generate(SolutionDesignModel designModel)
        {
            if (designModel == null) throw new ArgumentNullException(nameof(designModel));

            var totalClasses = designModel.Projects.Sum(p => p.Classes.Count);
            var totalInterfaces = designModel.Projects.Sum(p => p.Interfaces.Count);
            var totalMethods = designModel.Projects.Sum(p => p.Classes.Sum(c => c.Methods.Count));
            var largestProject = designModel.Projects
                .OrderByDescending(p => p.Classes.Count)
                .ThenBy(p => p.ProjectName, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            var layers = designModel.Projects
                .Select(p => new LayerClassificationModel
                {
                    ProjectName = p.ProjectName,
                    LayerName = ClassifyLayer(p)
                })
                .OrderBy(l => l.LayerName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(l => l.ProjectName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var layerSummary = layers
                .GroupBy(l => l.LayerName)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Key + ": " + g.Count())
                .ToList();

            return new CodebaseInsightsModel
            {
                TotalClasses = totalClasses,
                TotalInterfaces = totalInterfaces,
                AverageMethodsPerClass = totalClasses == 0 ? 0d : Math.Round((double)totalMethods / totalClasses, 2),
                LargestProject = largestProject == null ? string.Empty : largestProject.ProjectName,
                LargestProjectClassCount = largestProject == null ? 0 : largestProject.Classes.Count,
                LayerClassifications = layers,
                ArchitectureSummary = BuildArchitectureSummary(designModel, totalClasses, totalInterfaces, layerSummary)
            };
        }

        internal static string ClassifyLayer(ProjectDesignModel project)
        {
            var name = project.ProjectName ?? string.Empty;
            if (name.IndexOf(".Tests", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.EndsWith("Tests", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".Test", StringComparison.OrdinalIgnoreCase))
            {
                return "Testing";
            }

            if (project.IsFrontendProject ||
                string.Equals(project.ProjectType, "AngularFrontend", StringComparison.OrdinalIgnoreCase))
            {
                return "UI";
            }

            if (name.IndexOf(".Web", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0 ||
                string.Equals(project.ProjectType, "WebForms", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(project.ProjectType, "AspNetCore", StringComparison.OrdinalIgnoreCase))
            {
                return "UI";
            }

            if (name.IndexOf(".Business", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Service", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Workflow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Domain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                project.Classes.Any(c => c.Name.EndsWith("Service", StringComparison.OrdinalIgnoreCase)))
            {
                return "Business";
            }

            if (name.IndexOf(".Data", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Data", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Repository", StringComparison.OrdinalIgnoreCase) >= 0 ||
                project.Classes.Any(c => c.Name.EndsWith("Repository", StringComparison.OrdinalIgnoreCase) || c.Namespace.IndexOf("Data", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return "Data";
            }

            if (name.IndexOf(".Common", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf(".Shared", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Common", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Shared Utilities";
            }

            if (project.Classes.Any(c =>
                c.Name.EndsWith("Helper", StringComparison.OrdinalIgnoreCase) ||
                c.Name.EndsWith("Factory", StringComparison.OrdinalIgnoreCase) ||
                c.Name.EndsWith("Builder", StringComparison.OrdinalIgnoreCase) ||
                c.Name.EndsWith("Extensions", StringComparison.OrdinalIgnoreCase)))
            {
                return "Shared Utilities";
            }

            return "Business";
        }

        private static string BuildArchitectureSummary(SolutionDesignModel designModel, int totalClasses, int totalInterfaces, List<string> layerSummary)
        {
            return string.Format(
                "{0} spans {1} projects with {2} classes and {3} interfaces. Layer distribution: {4}. Runtime families include {5}.",
                designModel.SolutionName,
                designModel.Projects.Count,
                totalClasses,
                totalInterfaces,
                layerSummary.Count == 0 ? "not classified" : string.Join(", ", layerSummary),
                string.Join(", ", designModel.Projects.Select(p => p.RuntimeFamily).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase)));
        }
    }
}
