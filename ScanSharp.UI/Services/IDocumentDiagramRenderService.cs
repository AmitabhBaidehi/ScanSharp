using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.UI.Services
{
    public interface IDocumentDiagramRenderService
    {
        Task<string> RenderSvgAsync(string title, string mermaidText, CancellationToken cancellationToken);

        string BuildFallbackSvg(string title, string mermaidText, string reason);
    }
}
