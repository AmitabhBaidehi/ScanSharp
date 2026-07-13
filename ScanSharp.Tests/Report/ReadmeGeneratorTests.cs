using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using System.Collections.Generic;
using Xunit;

namespace ScanSharp.Tests.Report
{
    public class ReadmeGeneratorTests
    {
        [Fact]
        public void GenerateMarkdown_CreatesExecutiveReadmeWithVisualSections()
        {
            var generator = new ReadmeGenerator();
            var designModel = TestDesignModelFactory.Create();
            var assets = new List<DocumentDiagramAsset>
            {
                new DocumentDiagramAsset { Key = DocumentDiagramKeys.ReadmeArchitecture, ImagePath = "readme_assets/architecture.png", Caption = "Layered architecture showing UI, business, data, and shared platform responsibilities." },
                new DocumentDiagramAsset { Key = DocumentDiagramKeys.ReadmeFlow, ImagePath = "readme_assets/flow.png", Caption = "Solution collaboration view showing how requests move across major project boundaries." }
            };

            var content = generator.GenerateMarkdown(designModel, assets);

            Assert.Contains("# MockSolution README", content);
            Assert.Contains("> Executive Summary:", content);
            Assert.Contains("## What This System Does", content);
            Assert.Contains("## Architecture Overview", content);
            Assert.Contains("## Key Modules", content);
            Assert.Contains("## How Data Flows Through The System", content);
            Assert.Contains("## System Understanding", content);
            Assert.Contains("## Observations", content);
            Assert.Contains("![Layered architecture showing UI, business, data, and shared platform responsibilities.](readme_assets/architecture.png)", content);
            Assert.DoesNotContain("```mermaid", content);
            Assert.DoesNotContain("graph TD", content);
            Assert.DoesNotContain("Issue Summary", content);
            Assert.DoesNotContain("Quality Score", content);
            Assert.DoesNotContain("appears to be", content);
            Assert.DoesNotContain("likely", content);
        }
    }
}
