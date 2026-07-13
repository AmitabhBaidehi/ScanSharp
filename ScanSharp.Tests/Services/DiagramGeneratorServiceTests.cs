using ScanSharp.Core.Services;
using Xunit;

namespace ScanSharp.Tests.Services
{
    public class DiagramGeneratorServiceTests
    {
        [Fact]
        public void GenerateProjectDependencyDiagram_ShouldProduceMermaidGraph()
        {
            var service = new DiagramGeneratorService();
            var designModel = TestDesignModelFactory.Create();

            var diagram = service.GenerateProjectDependencyDiagram(designModel);

            Assert.Contains("graph TD", diagram);
            Assert.Contains("node_Mock_UI --> node_Mock_Core", diagram);
            Assert.Contains("classDef ui", diagram);
        }

        [Fact]
        public void GenerateClassDiagram_ShouldProduceMermaidClassDiagram()
        {
            var service = new DiagramGeneratorService();
            var designModel = TestDesignModelFactory.Create();

            var diagram = service.GenerateClassDiagram(designModel.Projects[0]);

            Assert.Contains("classDiagram", diagram);
            Assert.Contains("Mock_Core_OrderService", diagram);
            Assert.Contains("Mock_Core_IOrderService <|.. Mock_Core_OrderService", diagram);
        }

        [Fact]
        public void GenerateClassDiagram_ShouldLimitClassesWhenConfigured()
        {
            var service = new DiagramGeneratorService();
            var designModel = TestDesignModelFactory.Create();
            designModel.Projects[0].Classes.Add(new ScanSharp.Core.Models.ClassModel { Name = "ExtraOne", AccessModifier = "public" });
            designModel.Projects[0].Classes.Add(new ScanSharp.Core.Models.ClassModel { Name = "ExtraTwo", AccessModifier = "public" });

            var diagram = service.GenerateClassDiagram(designModel.Projects[0], 1);

            Assert.Contains("Top 1 classes shown", diagram);
        }
    }
}
