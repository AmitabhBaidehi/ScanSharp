using ScanSharp.Core.Services;
using Xunit;

namespace ScanSharp.Tests.Services
{
    public class CodebaseInsightsServiceTests
    {
        [Fact]
        public void Generate_ShouldProduceEnterpriseMetrics()
        {
            var service = new CodebaseInsightsService();
            var insights = service.Generate(TestDesignModelFactory.Create());

            Assert.Equal(2, insights.TotalClasses);
            Assert.Equal(1, insights.TotalInterfaces);
            Assert.Equal("Mock.Core", insights.LargestProject);
            Assert.True(insights.AverageMethodsPerClass > 0);
            Assert.Contains(insights.LayerClassifications, l => l.ProjectName == "Mock.UI" && l.LayerName == "UI");
            Assert.Contains("MockSolution spans 2 projects", insights.ArchitectureSummary);
        }
    }
}
