using ScanSharp.Core.Report;
using ScanSharp.Core.Models;
using System.Collections.Generic;
using Xunit;

namespace ScanSharp.Tests.Report
{
    public class LldGeneratorTests
    {
        [Fact]
        public void GenerateMarkdown_CreatesBoundedDeveloperFriendlySectionsAndClassDiagram()
        {
            var generator = new LldGenerator();
            var designModel = TestDesignModelFactory.Create();
            var assets = new List<DocumentDiagramAsset>
            {
                new DocumentDiagramAsset { Key = DocumentDiagramKeys.BuildLldProjectKey("Mock.Core"), ImagePath = "lld_assets/mock-core.png", Caption = "Class relationships for the key implementation types in Mock.Core." }
            };

            var content = generator.GenerateMarkdown(designModel, assets);

            Assert.Contains("# Low Level Design - MockSolution", content);
            Assert.Contains("> Engineering Summary:", content);
            Assert.Contains("## Project: Mock.Core", content);
            Assert.Contains("![Class relationships for the key implementation types in Mock.Core.](lld_assets/mock-core.png)", content);
            Assert.Contains("### Implementation Focus", content);
            Assert.Contains("### Class: OrderService", content);
            Assert.Contains("**Purpose**:", content);
            Assert.Contains("**Responsibilities**:", content);
            Assert.Contains("| Method | What it does | Why it matters |", content);
            Assert.DoesNotContain("Issues Detail", content);
            Assert.DoesNotContain("Rule Inventory", content);
            Assert.DoesNotContain("appears to", content);
            Assert.DoesNotContain("looks like", content);
            Assert.DoesNotContain("```mermaid", content);
        }
    }
}
