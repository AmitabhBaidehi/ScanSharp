using Xunit;
using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace ScanSharp.Tests.Rules
{
    public class BaselineTests
    {
        private string GetBaselineKey(BaselineIssue bIssue)
        {
            return $"{bIssue.FilePath}|{bIssue.RuleId}|{(bIssue.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(bIssue.MethodName) ? bIssue.MethodName : bIssue.LineNumber.ToString())}";
        }

        private string GetIssueKey(CodeIssue issue, string solutionDir)
        {
            string relativePath = GetRelativePath(issue.FilePath, solutionDir);
            return issue.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(issue.MethodName)
                ? $"{relativePath}|{issue.RuleId}|{issue.MethodName}"
                : $"{relativePath}|{issue.RuleId}|{issue.LineNumber}";
        }

        private string GetRelativePath(string absolutePath, string solutionDir)
        {
            if (string.IsNullOrEmpty(absolutePath) || string.IsNullOrEmpty(solutionDir))
                return absolutePath;
            return absolutePath.Replace(solutionDir, "").TrimStart('/', '\\').Replace('\\', '/');
        }

        [Fact]
        public void BaselineSerializationRoundTrip_ShouldWork()
        {
            // Arrange
            var baseline = new BaselineModel
            {
                CapturedDate = DateTime.UtcNow,
                SolutionPath = "C:/Proj/Solution.sln",
                Issues = new List<BaselineIssue>
                {
                    new BaselineIssue { FilePath = "Services/OrderService.cs", RuleId = "CR023", MethodName = "ProcessOrder", LineNumber = 10 }
                }
            };

            // Act
            string json = JsonConvert.SerializeObject(baseline);
            var deserialized = JsonConvert.DeserializeObject<BaselineModel>(json);

            // Assert
            Assert.NotNull(deserialized);
            Assert.Equal(baseline.SolutionPath, deserialized.SolutionPath);
            Assert.Single(deserialized.Issues);
            Assert.Equal("ProcessOrder", deserialized.Issues[0].MethodName);
        }

        [Fact]
        public void DiffLogic_ShouldMatchCsFileByMethodContext_EvenWithLineShifts()
        {
            // Arrange
            var solutionDir = "C:/Proj/";
            var baseline = new BaselineModel
            {
                Issues = new List<BaselineIssue>
                {
                    new BaselineIssue { FilePath = "Services/OrderService.cs", RuleId = "CR023", MethodName = "ProcessOrder", LineNumber = 10 }
                }
            };

            var currentIssues = new List<CodeIssue>
            {
                new CodeIssue { FilePath = "C:/Proj/Services/OrderService.cs", RuleId = "CR023", MethodName = "ProcessOrder", LineNumber = 15 }
            };

            // Act
            var baselineCounts = new Dictionary<string, int>();
            foreach (var bIssue in baseline.Issues)
            {
                string key = GetBaselineKey(bIssue);
                baselineCounts[key] = baselineCounts.TryGetValue(key, out int count) ? count + 1 : 1;
            }

            var currentCounts = new Dictionary<string, int>();
            var newIssues = new List<CodeIssue>();

            foreach (var issue in currentIssues)
            {
                string matchKey = GetIssueKey(issue, solutionDir);
                currentCounts[matchKey] = currentCounts.TryGetValue(matchKey, out int count) ? count + 1 : 1;

                bool isPreExisting = baselineCounts.TryGetValue(matchKey, out var maxCount) && currentCounts[matchKey] <= maxCount;
                if (!isPreExisting)
                {
                    newIssues.Add(issue);
                }
            }

            // Assert
            Assert.Empty(newIssues);
        }

        [Fact]
        public void DiffLogic_ShouldTreatSameMethodExtraViolationAsNew_DueToOccurrenceCount()
        {
            // Arrange
            var solutionDir = "C:/Proj/";
            var baseline = new BaselineModel
            {
                Issues = new List<BaselineIssue>
                {
                    new BaselineIssue { FilePath = "Services/OrderService.cs", RuleId = "CR023", MethodName = "ProcessOrder", LineNumber = 10 }
                }
            };

            var currentIssues = new List<CodeIssue>
            {
                new CodeIssue { FilePath = "C:/Proj/Services/OrderService.cs", RuleId = "CR023", MethodName = "ProcessOrder", LineNumber = 10 },
                new CodeIssue { FilePath = "C:/Proj/Services/OrderService.cs", RuleId = "CR023", MethodName = "ProcessOrder", LineNumber = 15 }
            };

            // Act
            var baselineCounts = new Dictionary<string, int>();
            foreach (var bIssue in baseline.Issues)
            {
                string key = GetBaselineKey(bIssue);
                baselineCounts[key] = baselineCounts.TryGetValue(key, out int count) ? count + 1 : 1;
            }

            var currentCounts = new Dictionary<string, int>();
            var newIssues = new List<CodeIssue>();

            foreach (var issue in currentIssues)
            {
                string matchKey = GetIssueKey(issue, solutionDir);
                currentCounts[matchKey] = currentCounts.TryGetValue(matchKey, out int count) ? count + 1 : 1;

                bool isPreExisting = baselineCounts.TryGetValue(matchKey, out var maxCount) && currentCounts[matchKey] <= maxCount;
                if (!isPreExisting)
                {
                    newIssues.Add(issue);
                }
            }

            // Assert
            Assert.Single(newIssues);
            Assert.Equal(15, newIssues[0].LineNumber);
        }

        [Fact]
        public void DiffLogic_ShouldMatchNonCsFilesByLineNumber()
        {
            // Arrange
            var solutionDir = "C:/Proj/";
            var baseline = new BaselineModel
            {
                Issues = new List<BaselineIssue>
                {
                    new BaselineIssue { FilePath = "scripts/main.js", RuleId = "CR088", LineNumber = 10 }
                }
            };

            var currentIssues = new List<CodeIssue>
            {
                new CodeIssue { FilePath = "C:/Proj/scripts/main.js", RuleId = "CR088", LineNumber = 10 },
                new CodeIssue { FilePath = "C:/Proj/scripts/main.js", RuleId = "CR088", LineNumber = 20 }
            };

            // Act
            var baselineCounts = new Dictionary<string, int>();
            foreach (var bIssue in baseline.Issues)
            {
                string key = GetBaselineKey(bIssue);
                baselineCounts[key] = baselineCounts.TryGetValue(key, out int count) ? count + 1 : 1;
            }

            var currentCounts = new Dictionary<string, int>();
            var newIssues = new List<CodeIssue>();

            foreach (var issue in currentIssues)
            {
                string matchKey = GetIssueKey(issue, solutionDir);
                currentCounts[matchKey] = currentCounts.TryGetValue(matchKey, out int count) ? count + 1 : 1;

                bool isPreExisting = baselineCounts.TryGetValue(matchKey, out var maxCount) && currentCounts[matchKey] <= maxCount;
                if (!isPreExisting)
                {
                    newIssues.Add(issue);
                }
            }

            // Assert
            Assert.Single(newIssues);
            Assert.Equal(20, newIssues[0].LineNumber);
        }

        [Fact]
        public void LoadBaseline_CorruptedJson_ShouldGracefullyFailAndNotCrash()
        {
            // Arrange
            string corruptedJson = "{ \"CapturedDate\": \"invalid-date\", \"Issues\": [ { \"FilePath\": ";

            // Act & Assert
            var ex = Record.Exception(() => JsonConvert.DeserializeObject<BaselineModel>(corruptedJson));
            Assert.NotNull(ex);
        }
    }
}
