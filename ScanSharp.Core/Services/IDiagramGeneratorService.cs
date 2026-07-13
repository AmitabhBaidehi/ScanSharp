using ScanSharp.Core.Models;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Generates Mermaid diagrams from the design model.
    /// </summary>
    public interface IDiagramGeneratorService
    {
        string GenerateProjectDependencyDiagram(SolutionDesignModel designModel);

        string GenerateLayeredArchitectureDiagram(SolutionDesignModel designModel);

        string GenerateClassDiagram(ProjectDesignModel projectDesignModel, int maxClasses = 12);
    }
}
