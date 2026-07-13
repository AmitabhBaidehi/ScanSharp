using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Generates a README document from extracted design metadata.
    /// </summary>
    public class ReadmeGenerator
    {
        private readonly ICodebaseInsightsService _insightsService;
        private readonly IDiagramGeneratorService _diagramGeneratorService;

        public ReadmeGenerator()
            : this(new CodebaseInsightsService(), new DiagramGeneratorService())
        {
        }

        public ReadmeGenerator(ICodebaseInsightsService insightsService, IDiagramGeneratorService diagramGeneratorService)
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
            var baseFileName = designModel.SolutionName + "_README";
            var files = new List<string>();

            switch (format)
            {
                case DocumentFormat.Markdown:
                    files.Add(DesignDocumentWriter.WriteMarkdown(outputDirectory, baseFileName, markdown));
                    break;
                case DocumentFormat.Pdf:
                    files.Add(DesignDocumentWriter.WritePdf(outputDirectory, baseFileName, designModel.SolutionName + " README", markdown.Split(new[] { Environment.NewLine }, StringSplitOptions.None)));
                    break;
                case DocumentFormat.Word:
                    files.Add(DesignDocumentWriter.WriteWord(outputDirectory, baseFileName, designModel.SolutionName + " README", markdown.Split(new[] { Environment.NewLine }, StringSplitOptions.None)));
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
            var keyModules = DocumentNarrativeHelper.SelectKeyProjects(designModel, 5).ToList();
            var observations = DocumentNarrativeHelper.BuildObservations(designModel, insights);
            var systemType = DocumentNarrativeHelper.InferSystemType(designModel);

            var sb = new StringBuilder();
            sb.AppendLine("# " + designModel.SolutionName + " README");
            sb.AppendLine();
            sb.AppendLine("> Executive Summary: " + DocumentNarrativeHelper.BuildBusinessPurpose(designModel, insights));
            sb.AppendLine();
            sb.AppendLine("## What This System Does");
            sb.AppendLine(DocumentNarrativeHelper.BuildBusinessPurpose(designModel, insights));
            sb.AppendLine();
            sb.AppendLine("The solution is arranged so stakeholders can trace a business request from user entry, through decision-making, into persistence, and back to the caller without reading raw source code.");
            sb.AppendLine();
            sb.AppendLine("## Architecture Overview");
            sb.AppendLine("The architecture separates user interaction, business execution, persistence, and shared support into distinct modules. That split keeps screens lightweight, keeps workflow decisions in the business layer, and keeps storage concerns behind clear boundaries.");
            sb.AppendLine();
            DocumentNarrativeHelper.AppendDiagram(sb, diagramAssets, DocumentDiagramKeys.ReadmeArchitecture, "Layered architecture showing UI, business, data, and shared platform responsibilities.");
            sb.AppendLine();
            sb.AppendLine("## Key Modules");
            foreach (var project in keyModules)
            {
                sb.AppendLine("### " + project.ProjectName);
                sb.AppendLine(DocumentNarrativeHelper.DescribeProjectResponsibility(project));
                sb.AppendLine();
            }
            sb.AppendLine("## How Data Flows Through The System");
            sb.AppendLine(DocumentNarrativeHelper.BuildRequestFlowStory());
            sb.AppendLine();
            DocumentNarrativeHelper.AppendDiagram(sb, diagramAssets, DocumentDiagramKeys.ReadmeFlow, "Solution collaboration view showing how requests move across major project boundaries.");
            sb.AppendLine();
            sb.AppendLine("## System Understanding");
            sb.AppendLine("- System Type: " + systemType + ".");
            sb.AppendLine("- Delivery Shape: The solution is organized around named project boundaries that map cleanly to architectural responsibilities.");
            sb.AppendLine("- Technology Direction: " + DocumentNarrativeHelper.DescribeTechnologyDirection(designModel));
            sb.AppendLine();
            sb.AppendLine("## Observations");
            foreach (var observation in observations)
            {
                sb.AppendLine("- " + observation);
            }
            sb.AppendLine();
            return sb.ToString();
        }
    }
}
