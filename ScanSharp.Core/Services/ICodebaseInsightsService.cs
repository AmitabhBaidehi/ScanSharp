using ScanSharp.Core.Models;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Generates enterprise insights from a Roslyn design model.
    /// </summary>
    public interface ICodebaseInsightsService
    {
        CodebaseInsightsModel Generate(SolutionDesignModel designModel);
    }
}
