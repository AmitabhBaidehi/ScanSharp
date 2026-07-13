using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Generates Mermaid diagrams from design metadata.
    /// </summary>
    public class DiagramGeneratorService : IDiagramGeneratorService
    {
        public string GenerateProjectDependencyDiagram(SolutionDesignModel designModel)
        {
            if (designModel == null) throw new ArgumentNullException(nameof(designModel));

            var sb = new StringBuilder();
            sb.AppendLine("%%{init: {'flowchart': {'htmlLabels': false, 'useMaxWidth': false, 'rankSpacing': 90, 'nodeSpacing': 50}}}%%");
            sb.AppendLine("graph TD");
            sb.AppendLine("    classDef ui fill:#2563EB,color:#FFFFFF,stroke:#93C5FD,stroke-width:1px;");
            sb.AppendLine("    classDef business fill:#16A34A,color:#FFFFFF,stroke:#86EFAC,stroke-width:1px;");
            sb.AppendLine("    classDef data fill:#EA580C,color:#FFFFFF,stroke:#FDBA74,stroke-width:1px;");
            sb.AppendLine("    classDef shared fill:#475569,color:#FFFFFF,stroke:#CBD5E1,stroke-width:1px;");
            sb.AppendLine("    classDef testing fill:#B91C1C,color:#FFFFFF,stroke:#FCA5A5,stroke-width:1px;");

            var grouped = designModel.Projects
                .GroupBy(CodebaseInsightsService.ClassifyLayer)
                .OrderBy(g => LayerOrder(g.Key))
                .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var group in grouped)
            {
                sb.AppendLine("    subgraph " + ToSubgraphId(group.Key) + "[\"" + Escape(group.Key) + "\"]");
                foreach (var project in group.OrderBy(p => p.ProjectName, StringComparer.OrdinalIgnoreCase))
                {
                    sb.AppendLine("        " + ToNodeId(project.ProjectName) + "[\"" + Escape(project.ProjectName) + "\"]");
                }
                sb.AppendLine("    end");
            }

            if (designModel.Dependencies.Count == 0)
            {
                sb.AppendLine("    no_dependencies[\"No explicit project dependencies\"]");
            }
            else
            {
                foreach (var dependency in designModel.Dependencies)
                {
                    sb.AppendLine("    " + ToNodeId(dependency.FromProject) + " --> " + ToNodeId(dependency.ToProject));
                }
            }

            foreach (var project in designModel.Projects)
            {
                sb.AppendLine("    class " + ToNodeId(project.ProjectName) + " " + GetMermaidClass(project));
            }

            return sb.ToString().TrimEnd();
        }

        public string GenerateLayeredArchitectureDiagram(SolutionDesignModel designModel)
        {
            if (designModel == null) throw new ArgumentNullException(nameof(designModel));

            var grouped = designModel.Projects
                .GroupBy(CodebaseInsightsService.ClassifyLayer)
                .OrderBy(g => LayerOrder(g.Key))
                .ToList();

            var sb = new StringBuilder();
            sb.AppendLine("%%{init: {'flowchart': {'htmlLabels': false, 'useMaxWidth': false, 'rankSpacing': 95, 'nodeSpacing': 55}}}%%");
            sb.AppendLine("graph TD");
            sb.AppendLine("    classDef ui fill:#2563EB,color:#FFFFFF,stroke:#93C5FD,stroke-width:1px;");
            sb.AppendLine("    classDef business fill:#16A34A,color:#FFFFFF,stroke:#86EFAC,stroke-width:1px;");
            sb.AppendLine("    classDef data fill:#EA580C,color:#FFFFFF,stroke:#FDBA74,stroke-width:1px;");
            sb.AppendLine("    classDef shared fill:#475569,color:#FFFFFF,stroke:#CBD5E1,stroke-width:1px;");
            sb.AppendLine("    classDef testing fill:#B91C1C,color:#FFFFFF,stroke:#FCA5A5,stroke-width:1px;");

            foreach (var layer in grouped)
            {
                sb.AppendLine("    subgraph " + ToSubgraphId(layer.Key) + "[\"" + Escape(BuildLayerTitle(layer.Key)) + "\"]");
                foreach (var project in layer.OrderBy(p => p.ProjectName, StringComparer.OrdinalIgnoreCase))
                {
                    sb.AppendLine("        " + ToNodeId(project.ProjectName) + "[\"" + Escape(project.ProjectName) + "\"]");
                }
                sb.AppendLine("    end");
            }

            foreach (var dependency in designModel.Dependencies)
            {
                sb.AppendLine("    " + ToNodeId(dependency.FromProject) + " --> " + ToNodeId(dependency.ToProject));
            }

            foreach (var project in designModel.Projects)
            {
                sb.AppendLine("    class " + ToNodeId(project.ProjectName) + " " + GetMermaidClass(project));
            }

            return sb.ToString().TrimEnd();
        }

        public string GenerateClassDiagram(ProjectDesignModel projectDesignModel, int maxClasses = 8)
        {
            if (projectDesignModel == null) throw new ArgumentNullException(nameof(projectDesignModel));

            var sb = new StringBuilder();
            sb.AppendLine("classDiagram");

            var includedClasses = projectDesignModel.Classes
                .OrderByDescending(c => c.Methods.Count + c.Properties.Count)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Take(Math.Max(1, maxClasses))
                .ToList();
            var includedClassNames = new HashSet<string>(includedClasses.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
            var includedInterfaces = projectDesignModel.Interfaces
                .Where(i => includedClasses.Any(c => c.Interfaces.Any(iface => string.Equals(iface, i.Name, StringComparison.OrdinalIgnoreCase))))
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var interfaceModel in includedInterfaces)
            {
                var interfaceId = ToClassId(projectDesignModel.ProjectName, interfaceModel.Name);
                sb.AppendLine("    class " + interfaceId + " {");
                sb.AppendLine("        <<interface>>");
                foreach (var method in interfaceModel.Methods.Take(5))
                {
                    sb.AppendLine("        +" + SanitizeSignature(method.Name, method.Parameters));
                }
                sb.AppendLine("    }");
            }

            foreach (var classModel in includedClasses.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
            {
                var classId = ToClassId(projectDesignModel.ProjectName, classModel.Name);
                sb.AppendLine("    class " + classId + " {");
                foreach (var property in classModel.Properties.Take(4))
                {
                    sb.AppendLine("        " + VisibilityPrefix(property.AccessModifier) + SanitizeMember(property.Name));
                }
                foreach (var method in classModel.Methods.Take(5))
                {
                    sb.AppendLine("        " + VisibilityPrefix(method.AccessModifier) + SanitizeSignature(method.Name, method.Parameters));
                }
                sb.AppendLine("    }");
            }

            foreach (var classModel in includedClasses.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
            {
                var classId = ToClassId(projectDesignModel.ProjectName, classModel.Name);
                if (!string.IsNullOrWhiteSpace(classModel.BaseClass) &&
                    includedClassNames.Contains(classModel.BaseClass))
                {
                    sb.AppendLine("    " + ToClassId(projectDesignModel.ProjectName, classModel.BaseClass) + " <|-- " + classId);
                }
                foreach (var interfaceName in classModel.Interfaces)
                {
                    if (includedInterfaces.Any(i => string.Equals(i.Name, interfaceName, StringComparison.OrdinalIgnoreCase)))
                    {
                        sb.AppendLine("    " + ToClassId(projectDesignModel.ProjectName, interfaceName) + " <|.. " + classId);
                    }
                }
            }

            if (projectDesignModel.Classes.Count > includedClasses.Count)
            {
                sb.AppendLine("    note for " + ToClassId(projectDesignModel.ProjectName, includedClasses[0].Name) + " \"Top " + includedClasses.Count + " classes shown\"");
            }

            return sb.ToString().TrimEnd();
        }

        private static string GetMermaidClass(ProjectDesignModel project)
        {
            switch (CodebaseInsightsService.ClassifyLayer(project))
            {
                case "UI":
                    return "ui";
                case "Business":
                    return "business";
                case "Data":
                    return "data";
                case "Testing":
                    return "testing";
                default:
                    return "shared";
            }
        }

        private static string ToNodeId(string value)
        {
            return "node_" + SanitizeIdentifier(value);
        }

        private static string ToSubgraphId(string value)
        {
            return "layer_" + SanitizeIdentifier(value);
        }

        private static string ToClassId(string projectName, string typeName)
        {
            return SanitizeIdentifier(projectName + "_" + typeName);
        }

        private static string SanitizeIdentifier(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "unknown";
            }

            var chars = value.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray();
            var sanitized = new string(chars);
            return char.IsDigit(sanitized[0]) ? "n" + sanitized : sanitized;
        }

        private static string SanitizeSignature(string methodName, IList<string> parameters)
        {
            var parameterNames = parameters == null
                ? string.Empty
                : string.Join(", ", parameters.Select(GetParameterName));
            return SanitizeMember(methodName) + "(" + parameterNames + ")";
        }

        private static string GetParameterName(string parameter)
        {
            if (string.IsNullOrWhiteSpace(parameter))
            {
                return "arg";
            }

            var trimmed = parameter.Trim();
            var lastSpace = trimmed.LastIndexOf(' ');
            return SanitizeMember(lastSpace >= 0 ? trimmed.Substring(lastSpace + 1) : trimmed);
        }

        private static string SanitizeMember(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "member";
            }

            return new string(value.Where(ch => char.IsLetterOrDigit(ch) || ch == '_').ToArray());
        }

        private static string VisibilityPrefix(string accessModifier)
        {
            switch ((accessModifier ?? string.Empty).ToLowerInvariant())
            {
                case "public":
                    return "+";
                case "protected":
                case "protected internal":
                case "private protected":
                    return "#";
                case "private":
                    return "-";
                default:
                    return "~";
            }
        }

        private static int LayerOrder(string layerName)
        {
            switch (layerName)
            {
                case "UI": return 0;
                case "Business": return 1;
                case "Data": return 2;
                case "Shared Utilities": return 3;
                case "Testing": return 4;
                default: return 5;
            }
        }

        private static string BuildLayerTitle(string layerName)
        {
            return string.IsNullOrWhiteSpace(layerName) ? "Architecture Layer" : layerName + " Layer";
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("\"", "'");
        }
    }
}
