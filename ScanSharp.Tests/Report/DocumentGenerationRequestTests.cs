using ScanSharp.Core.Models;
using Xunit;

namespace ScanSharp.Tests.Report
{
    public class DocumentGenerationRequestTests
    {
        [Fact]
        public void Request_Defaults_ShouldBeCorrect()
        {
            var request = new DocumentGenerationRequest();

            Assert.Equal(DocumentType.Readme, request.DocumentType);
            Assert.Equal(DocumentFormat.Markdown, request.Format);
        }

        [Fact]
        public void Request_Properties_ShouldSetCorrectly()
        {
            var request = new DocumentGenerationRequest();
            var solution = new SolutionModel();

            request.Solution = solution;
            request.ApiKey = "optional-key";
            request.OutputDirectory = "C:\\Temp";
            request.DocumentType = DocumentType.Hld;
            request.Format = DocumentFormat.Word;

            Assert.Same(solution, request.Solution);
            Assert.Equal("optional-key", request.ApiKey);
            Assert.Equal("C:\\Temp", request.OutputDirectory);
            Assert.Equal(DocumentType.Hld, request.DocumentType);
            Assert.Equal(DocumentFormat.Word, request.Format);
        }
    }
}
