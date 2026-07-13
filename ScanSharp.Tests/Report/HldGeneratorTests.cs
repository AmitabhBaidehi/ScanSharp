using ScanSharp.Core.Report;
using ScanSharp.Core.Models;
using System.Collections.Generic;
using Xunit;

namespace ScanSharp.Tests.Report
{
    public class HldGeneratorTests
    {
        [Fact]
        public void GenerateMarkdown_CreatesClientReadyArchitectureSectionsWithDiagrams()
        {
            var generator = new HldGenerator();
            var designModel = TestDesignModelFactory.Create();
            var assets = new List<DocumentDiagramAsset>
            {
                new DocumentDiagramAsset { Key = DocumentDiagramKeys.HldArchitecture, ImagePath = "hld_assets/architecture.png", Caption = "Layered architecture showing UI, business, data, and shared platform responsibilities." },
                new DocumentDiagramAsset { Key = DocumentDiagramKeys.HldFlow, ImagePath = "hld_assets/flow.png", Caption = "Request flow view showing how major projects collaborate during execution." }
            };

            var content = generator.GenerateMarkdown(designModel, assets);

            Assert.Contains("## 1. System Overview", content);
            Assert.Contains("## 2. Architecture Layers", content);
            Assert.Contains("## 3. Layer Dependency Rules", content);
            Assert.Contains("## 4. Request Flow", content);
            Assert.Contains("## 5. Architecture Diagram (ASCII)", content);
            Assert.Contains("## 6. Component Responsibilities", content);
            Assert.Contains("## 7. Engineering Observations", content);
            Assert.Contains("![Layered architecture showing UI, business, data, and shared platform responsibilities.](hld_assets/architecture.png)", content);
            Assert.DoesNotContain("Quality Metrics", content);
            Assert.DoesNotContain("Security Considerations", content);
            Assert.DoesNotContain("appears to be", content);
            Assert.DoesNotContain("likely", content);
            Assert.DoesNotContain("```mermaid", content);
        }
    }
}
