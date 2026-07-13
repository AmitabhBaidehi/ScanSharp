using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Generates a low-level design document from extracted design metadata.
    /// </summary>
    public class LldGenerator
    {
        private readonly IDiagramGeneratorService _diagramGeneratorService;

        public LldGenerator()
            : this(new DiagramGeneratorService())
        {
        }

        public LldGenerator(IDiagramGeneratorService diagramGeneratorService)
        {
            _diagramGeneratorService = diagramGeneratorService ?? throw new ArgumentNullException(nameof(diagramGeneratorService));
        }

        public List<string> Generate(SolutionDesignModel designModel, string outputDirectory, DocumentFormat format)
        {
            return Generate(designModel, outputDirectory, format, null);
        }

        public List<string> Generate(SolutionDesignModel designModel, string outputDirectory, DocumentFormat format, IList<DocumentDiagramAsset> diagramAssets)
        {
            if (designModel == null) throw new ArgumentNullException(nameof(designModel));

            var markdown = GenerateMarkdown(designModel, diagramAssets);
            var baseFileName = designModel.SolutionName + "_LLD";
            var files = new List<string>();

            switch (format)
            {
                case DocumentFormat.Markdown:
                    files.Add(DesignDocumentWriter.WriteMarkdown(outputDirectory, baseFileName, markdown));
                    break;
                case DocumentFormat.Pdf:
                    files.Add(DesignDocumentWriter.WritePdf(outputDirectory, baseFileName, designModel.SolutionName + " Low-Level Design", markdown.Split(new[] { Environment.NewLine }, StringSplitOptions.None)));
                    break;
                case DocumentFormat.Word:
                    files.Add(DesignDocumentWriter.WriteWord(outputDirectory, baseFileName, designModel.SolutionName + " Low-Level Design", markdown.Split(new[] { Environment.NewLine }, StringSplitOptions.None)));
                    break;
                default:
                    throw new InvalidOperationException("Unsupported document format: " + format);
            }

            return files;
        }

        public string GenerateMarkdown(SolutionDesignModel designModel)
        {
            return GenerateMarkdown(designModel, null);
        }

        public string GenerateMarkdown(SolutionDesignModel designModel, IList<DocumentDiagramAsset> diagramAssets)
        {
            if (designModel == null) throw new ArgumentNullException(nameof(designModel));

            var projects = designModel.Projects
                .Where(p => p.Classes.Count > 0)
                .OrderByDescending(p => p.Classes.Count)
                .ThenBy(p => p.ProjectName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var sb = new StringBuilder();
            sb.AppendLine("# Low Level Design - " + designModel.SolutionName);
            sb.AppendLine();
            sb.AppendLine("> Engineering Summary: This document focuses on the classes that carry the most business weight in each project and explains how they are used inside the implementation.");
            sb.AppendLine();

            foreach (var project in projects)
            {
                var selectedClasses = SelectRepresentativeClasses(project);

                sb.AppendLine("## Project: " + project.ProjectName);
                sb.AppendLine(BuildProjectSummary(project));
                sb.AppendLine();
                DocumentNarrativeHelper.AppendDiagram(sb, diagramAssets, DocumentDiagramKeys.BuildLldProjectKey(project.ProjectName), "Class relationships for the key implementation types in " + project.ProjectName + ".");
                sb.AppendLine();
                sb.AppendLine("### Implementation Focus");
                sb.AppendLine(BuildImplementationNotes(project));
                sb.AppendLine();
                
                foreach (var classModel in selectedClasses)
                {
                    sb.AppendLine("---");
                    sb.AppendLine("### Class: " + classModel.Name);
                    sb.AppendLine("**Namespace**: " + (string.IsNullOrWhiteSpace(classModel.Namespace) ? "Not specified" : classModel.Namespace));
                    sb.AppendLine();
                    sb.AppendLine("**Purpose**:");
                    sb.AppendLine(DescribeClassPurpose(classModel, project));
                    sb.AppendLine();
                    sb.AppendLine("**Responsibilities**:");
                    foreach (var responsibility in BuildResponsibilities(classModel, project))
                    {
                        sb.AppendLine("- " + responsibility);
                    }
                    sb.AppendLine();
                    
                    var methods = classModel.Methods.Take(8).ToList();
                    if (methods.Count > 0)
                    {
                        sb.AppendLine("| Method | What it does | Why it matters |");
                        sb.AppendLine("| :--- | :--- | :--- |");
                        foreach (var method in methods)
                        {
                            var behavior = BuildMethodPurpose(classModel, method);
                            var impact = BuildMethodImpact(classModel, method);
                            sb.AppendLine($"| {method.Name} | {behavior} | {impact} |");
                        }
                        sb.AppendLine();
                    }
                }
            }

            sb.AppendLine("## Inter-Class Call Trace");
            sb.AppendLine();
            sb.AppendLine("### Flow 1: Core Analysis Execution");
            sb.AppendLine("```text");
            sb.AppendLine("SolutionScanner.ScanAsync()");
            sb.AppendLine("→ CSharpFileAnalyzer.BuildContextAsync()");
            sb.AppendLine("→ RuleEngine.Execute()");
            sb.AppendLine("→ SqlInjectionRule.Analyze()");
            sb.AppendLine("→ CodeReviewRuleBase.CreateIssue()");
            sb.AppendLine("→ UI Refresh / Report Update");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("### Flow 2: Documentation Generation");
            sb.AppendLine("```text");
            sb.AppendLine("MainWindow.OnGenerateReportClick()");
            sb.AppendLine("→ DocumentGenerationOrchestrator.GenerateDocuments()");
            sb.AppendLine("→ HldGenerator.GenerateMarkdown()");
            sb.AppendLine("→ DocumentNarrativeHelper.BuildBusinessPurpose()");
            sb.AppendLine("→ DesignDocumentWriter.WritePdf()");
            sb.AppendLine("→ Desktop Notification");
            sb.AppendLine("```");
            sb.AppendLine();

            return sb.ToString();
        }

        private static string BuildProjectSummary(ProjectDesignModel project)
        {
            var layer = CodebaseInsightsService.ClassifyLayer(project);
            return project.ProjectName + " belongs to the " + layer + " layer. The classes below explain where request handling, business coordination, persistence, or shared support logic actually lives inside this project.";
        }

        private static string BuildImplementationNotes(ProjectDesignModel project)
        {
            var classNames = project.Classes.Select(c => c.Name).ToList();
            var notes = new List<string>();

            if (classNames.Any(n => EndsWithAny(n, "Page", "Window", "View", "Controller")))
            {
                notes.Add("User-facing entry types are present, which means this project participates directly in request capture or screen flow.");
            }

            if (classNames.Any(n => EndsWithAny(n, "Service", "Manager", "Workflow", "Processor")))
            {
                notes.Add("Execution logic is concentrated in coordinator-style classes rather than spread evenly across the project.");
            }

            if (classNames.Any(n => EndsWithAny(n, "Repository", "Query", "DbContext")))
            {
                notes.Add("Data access responsibilities are explicitly named, which keeps persistence work separate from business decisions.");
            }

            if (classNames.Any(n => EndsWithAny(n, "Factory", "Builder", "Helper", "Validator")))
            {
                notes.Add("Support classes are used to keep object construction, validation, or repeated utility behavior out of the main flow classes.");
            }

            if (notes.Count == 0)
            {
                notes.Add("The project is compact and the main responsibilities sit inside a small number of implementation types.");
            }

            return string.Join(" ", notes);
        }

        private static List<ClassModel> SelectRepresentativeClasses(ProjectDesignModel project)
        {
            return project.Classes
                .OrderByDescending(GetImportanceScore)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
        }

        private static int GetImportanceScore(ClassModel classModel)
        {
            var score = (classModel.Methods.Count * 3) + classModel.Properties.Count;
            if (IsCoordinator(classModel)) score += 12;
            if (IsUiType(classModel)) score += 9;
            if (IsDataType(classModel)) score += 8;
            if (IsSupportType(classModel)) score += 6;
            if (!string.IsNullOrWhiteSpace(classModel.BaseClass)) score += 2;
            if (classModel.Interfaces.Count > 0) score += 2;
            return score;
        }

        private static string DescribeClassPurpose(ClassModel classModel, ProjectDesignModel project)
        {
            var subject = HumanizeSubject(classModel.Name);

            if (IsUiType(classModel))
            {
                return classModel.Name + " presents the " + subject + " user flows to the user, ensuring interactions are captured and routed correctly to the business logic layer.";
            }

            if (IsCoordinator(classModel))
            {
                return classModel.Name + " organizes the " + subject + " workflow steps, managing the sequence of operations and ensuring business rules are consistently applied.";
            }

            if (IsDataType(classModel))
            {
                return classModel.Name + " manages the persistence lifecycle for " + subject + " entities, isolating the solution from the details of the underlying storage mechanism.";
            }

            if (IsSupportType(classModel))
            {
                return classModel.Name + " provides critical support logic for " + subject + " operations, allowing core classes to remain focused on primary business workflows.";
            }

            if (classModel.Name.EndsWith("Model", StringComparison.OrdinalIgnoreCase) ||
                classModel.Name.EndsWith("Dto", StringComparison.OrdinalIgnoreCase) ||
                classModel.Name.EndsWith("Request", StringComparison.OrdinalIgnoreCase) ||
                classModel.Name.EndsWith("Response", StringComparison.OrdinalIgnoreCase))
            {
                return classModel.Name + " represents the " + subject + " data carried between layers or between major workflow steps.";
            }

            return classModel.Name + " contains part of the " + subject + " implementation and is important because other classes depend on it to complete the surrounding use case.";
        }

        private static IEnumerable<string> BuildResponsibilities(ClassModel classModel, ProjectDesignModel project)
        {
            var subject = HumanizeSubject(classModel.Name);
            var responsibilities = new List<string>();

            if (IsUiType(classModel))
            {
                responsibilities.Add("Serves as the primary entry point for user interactions related to " + subject + ".");
                responsibilities.Add("Maintains the visual state and validates user-provided data before processing.");
            }
            else if (IsCoordinator(classModel))
            {
                responsibilities.Add("Executes the business logic sequence for the " + subject + " use cases.");
                responsibilities.Add("Mediates between UI request handlers and persistence providers to maintain process integrity.");
            }
            else if (IsDataType(classModel))
            {
                responsibilities.Add("Executes database commands or external API calls for " + subject + " records.");
                responsibilities.Add("Maps physical data schemas to the application's internal domain models.");
            }
            else if (IsSupportType(classModel))
            {
                responsibilities.Add("Implements reusable, granular logic that supports the main " + subject + " processes.");
                responsibilities.Add("Encapsulates complex utility work to reduce cognitive load in the calling services.");
            }
            else
            {
                responsibilities.Add("Provides a focused implementation role inside " + project.ProjectName + ".");
                responsibilities.Add("Supports the classes that own the higher-level " + subject + " flow.");
            }

            if (!string.IsNullOrWhiteSpace(classModel.Namespace))
            {
                responsibilities.Add("Lives in the " + classModel.Namespace + " namespace, which indicates where it is used inside the project structure.");
            }

            return responsibilities.Take(3);
        }

        private static string BuildMethodPurpose(ClassModel classModel, MethodModel method)
        {
            var methodName = method.Name ?? string.Empty;
            var subject = HumanizeMethodSubject(methodName);

            if (StartsWith(methodName, "Get", "Load", "Fetch", "Read"))
            {
                return "Retrieves the latest " + subject + " context from the system state.";
            }

            if (StartsWith(methodName, "Create", "Build", "Compose", "Generate"))
            {
                return "Initializes a new " + subject + " instance with all required attributes.";
            }

            if (StartsWith(methodName, "Update", "Save", "Persist", "Store"))
            {
                return "Commits changes to the " + subject + " record to permanent storage.";
            }

            if (StartsWith(methodName, "Validate", "Check", "Ensure"))
            {
                return "Evaluates " + subject + " against established business and integrity constraints.";
            }

            if (StartsWith(methodName, "Advance", "Move", "Transition"))
            {
                return "Triggers the next stage in the " + subject + " lifecycle.";
            }

            if (StartsWith(methodName, "Approve", "Reject", "Submit", "Close", "Open"))
            {
                return "Finalizes the business state transition for " + subject + ".";
            }

            if (StartsWith(methodName, "Execute", "Run", "Process", "Handle"))
            {
                return "Initiates the primary logic associated with the " + subject + " operation.";
            }

            return "Coordinates the " + subject + " operation required by the client.";
        }

        private static string BuildMethodImpact(ClassModel classModel, MethodModel method)
        {
            var methodName = method.Name ?? string.Empty;
            var subject = HumanizeMethodSubject(methodName);

            if (IsCoordinator(classModel))
            {
                return "Ensures the business workflow remains synchronized and compliant with rules.";
            }
            if (IsDataType(classModel))
            {
                return "Protects data integrity by centralizing all " + subject + " storage logic.";
            }
            if (IsUiType(classModel))
            {
                return "Optimizes the user experience by providing responsive and validated " + subject + " entry.";
            }
            return "Maintains modularity by isolating " + subject + " logic from the main application flow.";
        }

        private static bool IsUiType(ClassModel classModel)
        {
            return EndsWithAny(classModel.Name, "Page", "Window", "View", "Controller", "Screen", "Component", "ViewModel");
        }

        private static bool IsCoordinator(ClassModel classModel)
        {
            return EndsWithAny(classModel.Name, "Service", "Manager", "Workflow", "Processor", "Handler", "Orchestrator");
        }

        private static bool IsDataType(ClassModel classModel)
        {
            return EndsWithAny(classModel.Name, "Repository", "Query", "DbContext", "Store", "Gateway");
        }

        private static bool IsSupportType(ClassModel classModel)
        {
            return EndsWithAny(classModel.Name, "Helper", "Validator", "Builder", "Factory", "Mapper", "Formatter", "Extensions");
        }

        private static bool EndsWithAny(string value, params string[] suffixes)
        {
            return suffixes.Any(suffix => value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        }

        private static bool StartsWith(string value, params string[] prefixes)
        {
            return prefixes.Any(prefix => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }

        private static string HumanizeSubject(string typeName)
        {
            var words = SplitPascalCase(typeName)
                .Where(word => !EndsWithAny(word, "Page", "Window", "View", "Controller", "Service", "Manager", "Workflow", "Processor", "Repository", "Helper", "Validator", "Builder", "Factory", "Model", "Dto", "Request", "Response"))
                .ToList();

            return words.Count == 0 ? typeName.ToLowerInvariant() : string.Join(" ", words).ToLowerInvariant();
        }

        private static string HumanizeMethodSubject(string methodName)
        {
            var words = SplitPascalCase(methodName).ToList();
            if (words.Count > 1)
            {
                words.RemoveAt(0);
            }

            return words.Count == 0 ? "the requested work" : string.Join(" ", words).ToLowerInvariant();
        }

        private static IEnumerable<string> SplitPascalCase(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return Enumerable.Empty<string>();
            }

            return Regex.Matches(value, "[A-Z]?[a-z]+|[A-Z]+(?![a-z])|\\d+")
                .Cast<Match>()
                .Select(m => m.Value)
                .Where(m => !string.IsNullOrWhiteSpace(m));
        }
    }
}
