using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Report
{
    internal static class DocumentNarrativeHelper
    {
        private static readonly string[] GenericTokens =
        {
            "App", "Application", "Core", "Common", "Shared", "Business", "Data", "Service", "Services",
            "Manager", "Helper", "Utility", "Page", "Controller", "Model", "Dto", "Entity", "Repository",
            "Provider", "Builder", "Factory", "View", "ViewModel", "Window", "Tests", "Test"
        };

        public static void AppendDiagram(StringBuilder sb, IList<DocumentDiagramAsset> diagramAssets, string key, string fallbackCaption)
        {
            var asset = diagramAssets == null ? null : diagramAssets.FirstOrDefault(a => string.Equals(a.Key, key, StringComparison.OrdinalIgnoreCase));
            var caption = asset == null || string.IsNullOrWhiteSpace(asset.Caption) ? fallbackCaption : asset.Caption;
            var imagePath = asset == null ? string.Empty : asset.ImagePath;

            if (string.IsNullOrWhiteSpace(imagePath))
            {
                sb.AppendLine("Diagram unavailable: " + caption);
            }
            else
            {
                sb.AppendLine("![" + caption + "](" + imagePath.Replace("\\", "/") + ")");
            }
        }

        public static string InferSystemType(SolutionDesignModel designModel)
        {
            var keywords = CollectDomainKeywords(designModel, 6);
            if (keywords.Any(k => IsWorkflowKeyword(k)))
            {
                return "Workflow platform";
            }

            if (keywords.Any(k => IsDocumentationKeyword(k)))
            {
                return "Architecture analysis and documentation platform";
            }

            if (keywords.Any(k => IsIntegrationKeyword(k)))
            {
                return "Integration platform";
            }

            if (keywords.Any(k => IsRecordManagementKeyword(k)))
            {
                return "Operational record management platform";
            }

            return "Layered line-of-business application";
        }

        public static string BuildBusinessPurpose(SolutionDesignModel designModel, CodebaseInsightsModel insights)
        {
            var keywords = CollectDomainKeywords(designModel, 5);
            var keyPhrase = JoinWords(keywords);

            if (keywords.Any(k => IsDocumentationKeyword(k)))
            {
                return designModel.SolutionName + " scans application source code, extracts architecture structure, renders dependency diagrams, and publishes client-ready design documents for engineering and review teams.";
            }

            if (keywords.Any(k => IsWorkflowKeyword(k)))
            {
                return designModel.SolutionName + " manages " + keyPhrase.ToLowerInvariant() + " work by guiding requests through user interaction, business decisions, data updates, and supporting shared services.";
            }

            if (keywords.Any(k => IsRecordManagementKeyword(k)))
            {
                return designModel.SolutionName + " handles " + keyPhrase.ToLowerInvariant() + " operations across the user interface, business rules, persistence, and shared utility modules.";
            }

            return designModel.SolutionName + " is organized to capture requests, apply business rules, persist results, and expose the system structure in a way that delivery teams and client stakeholders can follow.";
        }

        public static IEnumerable<ProjectDesignModel> SelectKeyProjects(SolutionDesignModel designModel, int maxProjects)
        {
            return designModel.Projects
                .OrderByDescending(GetProjectWeight)
                .ThenBy(p => p.ProjectName, StringComparer.OrdinalIgnoreCase)
                .Take(Math.Max(1, maxProjects))
                .ToList();
        }

        public static string DescribeProjectResponsibility(ProjectDesignModel project)
        {
            var layer = CodebaseInsightsService.ClassifyLayer(project);
            var subject = GetProjectSubject(project);

            switch (layer)
            {
                case "UI":
                    return project.ProjectName + " provides the user-facing interface components for " + subject + ". It captures user intent, validates initial input, and delegates control to the core business orchestration layer.";
                case "Business":
                    return project.ProjectName + " implements the core business orchestration for " + subject + ". It coordinates complex workflows, enforces domain-specific rules, and mediates between the presentation and persistence layers.";
                case "Data":
                    return project.ProjectName + " manages the persistence lifecycle and external integrations for " + subject + ". It ensures data integrity through controlled access to the underlying storage mechanisms and external adaptors.";
                case "Shared Utilities":
                    return project.ProjectName + " defines the shared horizontal contracts and helper types used across the solution. It promotes code reuse and consistency for " + subject + " operations.";
                case "Testing":
                    return project.ProjectName + " executes automated validation suites to ensure the stability and correctness of " + subject + " logic across the entire solution.";
                default:
                    return project.ProjectName + " provides specialized implementation services within the platform to maintain a focused separation of concerns.";
            }
        }

        public static List<string> BuildObservations(SolutionDesignModel designModel, CodebaseInsightsModel insights)
        {
            var observations = new List<string>
            {
                BuildCouplingObservation(designModel),
                BuildComplexityObservation(insights),
                BuildPatternObservation(designModel),
                BuildLayerObservation(insights)
            };

            return observations
                .Where(o => !string.IsNullOrWhiteSpace(o))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string DescribeTechnologyDirection(SolutionDesignModel designModel)
        {
            var runtimes = designModel.Projects
                .Select(p => p.RuntimeFamily)
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(r => r, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var technologies = designModel.Projects
                .SelectMany(p => p.DetectedTechnologies)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                .Take(6)
                .ToList();

            if (runtimes.Count == 0 && technologies.Count == 0)
            {
                return "The implementation is built on a standard .NET stack with conventional project boundaries.";
            }

            var runtimeText = runtimes.Count == 0 ? "a .NET delivery stack" : string.Join(", ", runtimes);
            var technologyText = technologies.Count == 0 ? string.Empty : " alongside " + string.Join(", ", technologies);
            return "The solution runs on " + runtimeText + technologyText + ".";
        }

        public static List<string[]> BuildRequestFlowTable(CodebaseInsightsModel insights)
        {
            var uiProjects = insights.LayerClassifications.Where(l => l.LayerName == "UI").Select(l => l.ProjectName).ToList();
            var businessProjects = insights.LayerClassifications.Where(l => l.LayerName == "Business").Select(l => l.ProjectName).ToList();
            var dataProjects = insights.LayerClassifications.Where(l => l.LayerName == "Data").Select(l => l.ProjectName).ToList();
            var sharedProjects = insights.LayerClassifications.Where(l => l.LayerName == "Shared Utilities").Select(l => l.ProjectName).ToList();

            return new List<string[]>
            {
                new[] { "1", "Request Capture", JoinOrFallback(uiProjects, "UI Layer"), "Capture user intent, screen actions, or API triggers to initiate the business use case." },
                new[] { "2", "Business Logic Orchestration", JoinOrFallback(businessProjects, "Business Layer"), "Coordinate the workflow, apply validation rules, and sequence process steps." },
                new[] { "3", "Shared Support Execution", JoinOrFallback(sharedProjects, "Shared Layer"), "Leverage cross-cutting components for reusable logic, contracts, or utility functions." },
                new[] { "4", "Data Persistence/Retrieval", JoinOrFallback(dataProjects, "Data Layer"), "Exchange information with the database or external systems to maintain state consistency." },
                new[] { "5", "Response Delivery", JoinOrFallback(uiProjects, "UI Layer"), "Present updated state, generated documents, or confirmation feedback to the end user." }
            };
        }

        public static string BuildRequestFlowStory()
        {
            return @"
## How the System Works

1. User interacts with UI layer
2. Request goes to business services
3. Services validate and process logic
4. Data layer persists information
5. Response flows back to UI
";
        }

        public static string BuildComponentInteractionNarrative(SolutionDesignModel designModel, CodebaseInsightsModel insights)
        {
            if (designModel.Dependencies.Count == 0)
            {
                return "The projects are loosely connected. Most behavior stays within a single module, which keeps change impact localized and simplifies ownership.";
            }

            var strongestDependencies = designModel.Dependencies
                .GroupBy(d => d.FromProject + "->" + d.ToProject)
                .Select(g => g.First())
                .Take(4)
                .Select(d => d.FromProject + " calls into " + d.ToProject + " when the request crosses from one responsibility area into another.")
                .ToList();

            var businessProjects = insights.LayerClassifications.Where(l => l.LayerName == "Business").Select(l => l.ProjectName).ToList();
            if (businessProjects.Count > 0)
            {
                strongestDependencies.Add(JoinOrFallback(businessProjects, "The business layer") + " forms the coordination point that keeps workflow decisions out of the UI and persistence layers.");
            }

            return string.Join(" ", strongestDependencies);
        }

        public static string DescribeLayerResponsibilities(string layerName)
        {
            switch (layerName)
            {
                case "UI":
                    return "Captures user interactions, manages screen navigation, and assembles the initial request context for the platform.";
                case "Business":
                    return "Coordinates core application workflows, enforces domain logic, and orchestrates interactions between UI and data providers.";
                case "Data":
                    return "Owns the persistence lifecycle, including structured queries, state updates, and external integration adaptors.";
                case "Shared Utilities":
                    return "Provides the horizontal support tissue of the solution, including shared models, reusable helpers, and cross-cutting contracts.";
                case "Testing":
                    return "Ensures solution stability by validating execution paths and preventing regression in business-critical logic.";
                default:
                    return "Encapsulates a specific implementation domain to maintain separation of concerns within the codebase.";
            }
        }

        public static List<string> GetLayerDependencyRules()
        {
            return new List<string>
            {
                "UI → Business: Interaction components only depend on the coordination layer to trigger workflows.",
                "Business → Data + Shared: Coordination logic reaches down to persistence and horizontal utilities for execution.",
                "Data → Shared: Persistence services only use common contracts and primitives.",
                "No Upward Dependencies: Lower layers (Data, Shared) never reference higher layers (UI, Business) to ensure portability."
            };
        }

        private static int GetProjectWeight(ProjectDesignModel project)
        {
            return (project.Classes.Count * 4) + (project.Interfaces.Count * 2) + project.ProjectReferences.Count;
        }

        private static string BuildCouplingObservation(SolutionDesignModel designModel)
        {
            if (designModel.Projects.Count == 0)
            {
                return string.Empty;
            }

            var dependencyDensity = (double)designModel.Dependencies.Count / Math.Max(1, designModel.Projects.Count);
            if (dependencyDensity >= 1.5d)
            {
                return "Project coupling is active across multiple boundaries, so coordinated changes should be reviewed as end-to-end flows rather than isolated file edits.";
            }

            if (designModel.Dependencies.Count == 0)
            {
                return "Project coupling is light, which reduces cross-module blast radius during change.";
            }

            return "Project dependencies are present but still easy to follow, which supports controlled enhancement work.";
        }

        private static string BuildComplexityObservation(CodebaseInsightsModel insights)
        {
            if (insights.AverageMethodsPerClass >= 8d)
            {
                return "Business behavior is concentrated in richer implementation classes, so service ownership and review discipline are important.";
            }

            if (insights.AverageMethodsPerClass >= 4d)
            {
                return "Implementation complexity is moderate and consistent with a business application that centralizes behavior into a manageable set of classes.";
            }

            return "Implementation complexity is compact, which makes the codebase easier to navigate and onboard into.";
        }

        private static string BuildPatternObservation(SolutionDesignModel designModel)
        {
            var classNames = designModel.Projects.SelectMany(p => p.Classes).Select(c => c.Name).ToList();
            var hasServicePattern = classNames.Any(n => n.EndsWith("Service", StringComparison.OrdinalIgnoreCase));
            var hasRepositoryPattern = classNames.Any(n => n.EndsWith("Repository", StringComparison.OrdinalIgnoreCase));
            var hasFactoryPattern = classNames.Any(n => n.EndsWith("Factory", StringComparison.OrdinalIgnoreCase) || n.EndsWith("Builder", StringComparison.OrdinalIgnoreCase));

            if (hasServicePattern && hasRepositoryPattern)
            {
                return "The codebase separates business orchestration from persistence work through service and repository roles.";
            }

            if (hasFactoryPattern)
            {
                return "Factory or builder classes are used to control object creation and keep setup logic out of the main workflow path.";
            }

            return "The codebase follows clear role-based naming, which makes the architectural split easy to explain.";
        }

        private static string BuildLayerObservation(CodebaseInsightsModel insights)
        {
            var layerCount = insights.LayerClassifications.Select(l => l.LayerName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            return "The solution expresses " + layerCount + " identifiable architectural layers, which gives teams a clear ownership model.";
        }

        private static List<string> CollectDomainKeywords(SolutionDesignModel designModel, int maxKeywords)
        {
            var tokens = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var names = designModel.Projects.Select(p => p.ProjectName)
                .Concat(designModel.Projects.SelectMany(p => p.Classes.Select(c => c.Name)));

            foreach (var token in names.SelectMany(SplitNameIntoTokens))
            {
                if (token.Length < 3 || GenericTokens.Contains(token, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!tokens.ContainsKey(token))
                {
                    tokens[token] = 0;
                }

                tokens[token]++;
            }

            return tokens
                .OrderByDescending(k => k.Value)
                .ThenBy(k => k.Key, StringComparer.OrdinalIgnoreCase)
                .Take(maxKeywords)
                .Select(k => k.Key)
                .ToList();
        }

        private static string GetProjectSubject(ProjectDesignModel project)
        {
            var parts = SplitNameIntoTokens(project.ProjectName)
                .Where(p => !GenericTokens.Contains(p, StringComparer.OrdinalIgnoreCase))
                .ToList();

            return parts.Count == 0 ? project.ProjectName : string.Join(" ", parts).ToLowerInvariant();
        }

        private static IEnumerable<string> SplitNameIntoTokens(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return Enumerable.Empty<string>();
            }

            return Regex.Matches(value.Replace(".", " "), "[A-Z]?[a-z]+|[A-Z]+(?![a-z])|\\d+")
                .Cast<Match>()
                .Select(m => m.Value)
                .Where(v => !string.IsNullOrWhiteSpace(v));
        }

        private static string JoinWords(IList<string> words)
        {
            if (words == null || words.Count == 0)
            {
                return "business operations";
            }

            if (words.Count == 1)
            {
                return words[0];
            }

            if (words.Count == 2)
            {
                return words[0] + " and " + words[1];
            }

            return string.Join(", ", words.Take(words.Count - 1)) + ", and " + words.Last();
        }

        private static string JoinOrFallback(IList<string> values, string fallback)
        {
            return values == null || values.Count == 0 ? fallback : string.Join(", ", values);
        }

        private static bool IsWorkflowKeyword(string value)
        {
            return MatchesAny(value, "workflow", "phase", "stage", "approval", "resolution", "investigation", "task", "lifecycle");
        }

        private static bool IsDocumentationKeyword(string value)
        {
            return MatchesAny(value, "scan", "report", "document", "diagram", "architecture", "design");
        }

        private static bool IsIntegrationKeyword(string value)
        {
            return MatchesAny(value, "integration", "connector", "adapter", "gateway", "sync");
        }

        private static bool IsRecordManagementKeyword(string value)
        {
            return MatchesAny(value, "case", "record", "order", "request", "customer", "issue", "ticket");
        }

        private static bool MatchesAny(string value, params string[] candidates)
        {
            return candidates.Any(c => string.Equals(value, c, StringComparison.OrdinalIgnoreCase));
        }
    }
}
