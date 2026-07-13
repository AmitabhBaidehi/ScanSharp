using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents the design-level structure of a single project.
    /// </summary>
    public class ProjectDesignModel
    {
        public string ProjectName { get; set; } = string.Empty;

        public string ProjectType { get; set; } = "Unknown";

        public string TargetFramework { get; set; } = string.Empty;

        public bool IsSdkStyle { get; set; }

        public bool UsesLegacyPackagesConfig { get; set; }

        public bool HasGlobalAsax { get; set; }

        public bool IsFrontendProject { get; set; }

        public string RuntimeFamily { get; set; } = string.Empty;

        public FrontendProjectModel FrontendProject { get; set; }

        public List<string> DetectedTechnologies { get; set; } = new List<string>();

        public List<ClassModel> Classes { get; set; } = new List<ClassModel>();

        public List<InterfaceModel> Interfaces { get; set; } = new List<InterfaceModel>();

        public List<ProjectReferenceModel> ProjectReferences { get; set; } = new List<ProjectReferenceModel>();

        public List<NamespaceModel> Namespaces { get; set; } = new List<NamespaceModel>();
    }
}
