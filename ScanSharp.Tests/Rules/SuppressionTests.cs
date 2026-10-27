using Xunit;
using ScanSharp.Core.Rules;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Tests.Rules
{
    public class MockSuppressionRule : ICodeReviewRule
    {
        public string RuleId => "CR023";
        public string Title => "Mock rule for suppression test";
        public string Description => "Mock rule for suppression test";
        public string Category => "Security";
        public Severity Severity => Severity.High;
        public bool IsEnabled { get; set; } = true;
        public string SuggestedFix { get; set; } = string.Empty;

        public bool AppliesTo(string fileType) => true;

        public List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            for (int i = 0; i < context.Lines.Length; i++)
            {
                if (context.Lines[i].Contains("flagme"))
                {
                    issues.Add(new CodeIssue
                    {
                        RuleId = RuleId,
                        FileName = context.FileName,
                        FilePath = context.FilePath,
                        LineNumber = i + 1,
                        IssueType = Category,
                        Severity = Severity,
                        Description = Description
                    });
                }
            }
            return issues;
        }
    }

    public class SuppressionTests
    {
        [Fact]
        public void InlineSingleLineSuppression_ShouldSuppressIssue()
        {
            // Arrange
            var rule = new MockSuppressionRule();
            var engine = new RuleEngine(new List<ICodeReviewRule> { rule });
            var context = new FileContext
            {
                FileName = "test.cs",
                FileType = "cs",
                Lines = new[]
                {
                    "// scansharp-disable-next-line CR023",
                    "var x = 1; // flagme",
                    "var y = 2; // flagme"
                }
            };

            // Act
            var issues = engine.Execute(context);

            // Assert
            Assert.Equal(2, issues.Count);
            
            var suppressed = issues.FirstOrDefault(i => i.LineNumber == 2);
            var active = issues.FirstOrDefault(i => i.LineNumber == 3);

            Assert.NotNull(suppressed);
            Assert.True(suppressed.IsSuppressed);

            Assert.NotNull(active);
            Assert.False(active.IsSuppressed);
        }

        [Fact]
        public void InlineBlockSuppression_ShouldSuppressRange()
        {
            // Arrange
            var rule = new MockSuppressionRule();
            var engine = new RuleEngine(new List<ICodeReviewRule> { rule });
            var context = new FileContext
            {
                FileName = "test.cs",
                FileType = "cs",
                Lines = new[]
                {
                    "// flagme", // Line 1 - active
                    "// scansharp-disable CR023", // Line 2
                    "// flagme", // Line 3 - suppressed
                    "// flagme", // Line 4 - suppressed
                    "// scansharp-restore CR023", // Line 5
                    "// flagme" // Line 6 - active
                }
            };

            // Act
            var issues = engine.Execute(context);

            // Assert
            Assert.Equal(4, issues.Count);
            
            Assert.False(issues.First(i => i.LineNumber == 1).IsSuppressed);
            Assert.True(issues.First(i => i.LineNumber == 3).IsSuppressed);
            Assert.True(issues.First(i => i.LineNumber == 4).IsSuppressed);
            Assert.False(issues.First(i => i.LineNumber == 6).IsSuppressed);
        }

        [Fact]
        public void InlineSuppressionTypo_ShouldNotSuppress()
        {
            // Arrange
            var rule = new MockSuppressionRule();
            var engine = new RuleEngine(new List<ICodeReviewRule> { rule });
            var context = new FileContext
            {
                FileName = "test.cs",
                FileType = "cs",
                Lines = new[]
                {
                    "// scansharp-disable-next-line CR023x", // Typo in Rule ID
                    "var x = 1; // flagme",
                    "// scansharp-disable CR02", // Typo in Rule ID
                    "var y = 2; // flagme"
                }
            };

            // Act
            var issues = engine.Execute(context);

            // Assert
            Assert.Equal(2, issues.Count);
            Assert.All(issues, i => Assert.False(i.IsSuppressed));
        }

        [Theory]
        [InlineData("**/Legacy/*.cs", "C:/Proj/Mock.Core/Legacy/OrderService.cs", true)]
        [InlineData("**/Legacy/*.cs", "C:/Proj/Mock.Core/Services/OrderService.cs", false)]
        [InlineData("*.cs", "C:/Proj/Mock.Core/OrderService.cs", true)]
        [InlineData("*.cs", "C:/Proj/Mock.Core/OrderService.js", false)]
        [InlineData("**/Tests/**", "C:/Proj/Mock.Core/Tests/Unit/RuleTests.cs", true)]
        public void MatchGlob_ShouldCorrectlyMatchPatterns(string pattern, string path, bool expectedResult)
        {
            // Act
            bool result = SolutionScanner.MatchGlob(pattern, path);

            // Assert
            Assert.Equal(expectedResult, result);
        }
    }
}
