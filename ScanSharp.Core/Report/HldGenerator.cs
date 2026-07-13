using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Generates a high-level design document from extracted design metadata.
    /// </summary>
    public class HldGenerator
    {
        private readonly ICodebaseInsightsService _insightsService;
        private readonly IDiagramGeneratorService _diagramGeneratorService;

        public HldGenerator()
            : this(new CodebaseInsightsService(), new DiagramGeneratorService())
        {
        }

        public HldGenerator(ICodebaseInsightsService insightsService, IDiagramGeneratorService diagramGeneratorService)
        {
            _insightsService = insightsService ?? throw new ArgumentNullException(nameof(insightsService));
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
            var baseFileName = designModel.SolutionName + "_HLD";
            var files = new List<string>();

            switch (format)
            {
                case DocumentFormat.Markdown:
                    files.Add(DesignDocumentWriter.WriteMarkdown(outputDirectory, baseFileName, markdown));
                    break;
                case DocumentFormat.Pdf:
                    files.Add(DesignDocumentWriter.WritePdf(outputDirectory, baseFileName, designModel.SolutionName + " High-Level Design", markdown.Split(new[] { Environment.NewLine }, StringSplitOptions.None)));
                    break;
                case DocumentFormat.Word:
                    files.Add(DesignDocumentWriter.WriteWord(outputDirectory, baseFileName, designModel.SolutionName + " High-Level Design", markdown.Split(new[] { Environment.NewLine }, StringSplitOptions.None)));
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

            var insights = _insightsService.Generate(designModel);
            var observations = DocumentNarrativeHelper.BuildObservations(designModel, insights);

            var sb = new StringBuilder();
            sb.AppendLine("# High Level Design - " + designModel.SolutionName);
            sb.AppendLine();
            sb.AppendLine("## 1. System Overview");
            sb.AppendLine(DocumentNarrativeHelper.BuildBusinessPurpose(designModel, insights));
            sb.AppendLine();
            sb.AppendLine("The design separates request entry, business workflow, persistence, and common support work so each responsibility can evolve independently. This architecture simplifies maintenance and provides a clear separation of concerns that eases technical onboarding.");
            sb.AppendLine();
            sb.AppendLine("## 2. Architecture Layers");
            sb.AppendLine("| Layer | Projects | Responsibility |");
            sb.AppendLine("| :--- | :--- | :--- |");
            
            foreach (var group in insights.LayerClassifications.GroupBy(l => l.LayerName).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                var projects = string.Join("<br/>", group.Select(item => item.ProjectName));
                var responsibility = DocumentNarrativeHelper.DescribeLayerResponsibilities(group.Key);
                sb.AppendLine($"| {group.Key} | {projects} | {responsibility} |");
            }
            sb.AppendLine();

            DocumentNarrativeHelper.AppendDiagram(sb, diagramAssets, DocumentDiagramKeys.HldArchitecture, "Layered architecture showing UI, business, data, and shared platform responsibilities.");
            sb.AppendLine();

            sb.AppendLine("## 3. Layer Dependency Rules");
            foreach (var rule in DocumentNarrativeHelper.GetLayerDependencyRules())
            {
                sb.AppendLine("* " + rule);
            }
            sb.AppendLine();

            sb.AppendLine("## 4. Request Flow");
            sb.AppendLine("| Step | Action | Layer | Notes |");
            sb.AppendLine("| :--- | :--- | :--- | :--- |");
            foreach (var step in DocumentNarrativeHelper.BuildRequestFlowTable(insights))
            {
                sb.AppendLine($"| {step[0]} | {step[1]} | {step[2]} | {step[3]} |");
            }
            sb.AppendLine();

            DocumentNarrativeHelper.AppendDiagram(sb, diagramAssets, DocumentDiagramKeys.HldFlow, "Request flow view showing how major projects collaborate during execution.");
            sb.AppendLine();

            sb.AppendLine("## 5. Architecture Diagram (ASCII)");
            sb.AppendLine("```text");
            sb.AppendLine("      [ User Browser / Client ]");
            sb.AppendLine("                 ↓");
            sb.AppendLine("         [ UI Layer (WPF/Web) ]");
            sb.AppendLine("                 ↓ calls");
            sb.AppendLine("      [ Business / Orchestration ]");
            sb.AppendLine("        ↙                ↘");
            sb.AppendLine("[ Data / Storage ]    [ Shared Utilities ]");
            sb.AppendLine("```");
            sb.AppendLine();

            sb.AppendLine("## 6. Component Responsibilities");
            foreach (var project in designModel.Projects.Take(10)) // Focus on the most important projects
            {
                sb.AppendLine($"**{project.ProjectName}**");
                sb.AppendLine(DocumentNarrativeHelper.DescribeProjectResponsibility(project));
                sb.AppendLine();
            }

            sb.AppendLine("## 7. Engineering Observations");
            sb.AppendLine("- **System Classification**: " + DocumentNarrativeHelper.InferSystemType(designModel));
            foreach (var observation in observations)
            {
                sb.AppendLine("- " + observation);
            }
            sb.AppendLine();
            
            return sb.ToString();
        }
    }
}
