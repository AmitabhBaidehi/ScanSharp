using Xunit;
using ScanSharp.Core.Report;
using ScanSharp.Core.Models;
using System.Collections.Generic;
using System.IO;

namespace ScanSharp.Tests.Report
{
    public class ExcelReportTests
    {
        [Fact]
        public void ExportExcel_ShouldCreateFile()
        {
            // Arrange
            var generator = new ExcelReportGenerator();
            var result = new ScanResult {
                SolutionName = "TestSolution",
                Issues = new List<CodeIssue> {
                    new CodeIssue { RuleId = "TEST", Severity = Severity.High, IssueType = "Security" },
                    new CodeIssue { RuleId = "TEST2", Severity = Severity.Low, IssueType = "Documentation" }
                },
                Summary = new ScanSummary { TotalIssuesFound = 1 }
            };
            var path = "test_report.xlsx";

            // Act
            generator.ExportToExcel(result, path);

            // Assert
            Assert.True(File.Exists(path));
            File.Delete(path);
        }
    }
}
