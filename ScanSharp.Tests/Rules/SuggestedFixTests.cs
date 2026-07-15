using Xunit;
using ScanSharp.Core.Models;
using ScanSharp.Core.Rules;
using System;
using System.IO;
using System.Linq;

namespace ScanSharp.Tests.Rules
{
    public class SuggestedFixTests
    {
        [Fact]
        public void SuggestedFix_ShouldBePopulatedFromRulesJson_ForSampleRules()
        {
            // Arrange
            var ruleLoader = new RuleLoader();
            string rulesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
            
            // Act
            var rules = ruleLoader.LoadAll(rulesPath);

            // Assert
            Assert.NotEmpty(rules);

            // Check 10 representative rules spanning Security, Performance, and SharePoint categories
            string[] testRuleIds = {
                "CR023", "CR024", "CR025", "CR026", "CR027", "CR028", // Security
                "CR030", "CR031",                                     // Performance
                "CR041", "CR043"                                      // SharePoint
            };

            foreach (var ruleId in testRuleIds)
            {
                var rule = rules.FirstOrDefault(r => r.RuleId == ruleId);
                Assert.NotNull(rule);
                Assert.False(string.IsNullOrEmpty(rule.SuggestedFix), $"SuggestedFix for {ruleId} should not be empty.");
                Assert.NotEqual("Fix: Refer to rule guidelines.", rule.SuggestedFix);
                Assert.StartsWith("Fix:", rule.SuggestedFix);
            }
        }

        [Fact]
        public void CodeIssue_CreatedByRule_ShouldInheritSuggestedFix()
        {
            // Arrange
            var ruleLoader = new RuleLoader();
            string rulesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
            var rules = ruleLoader.LoadAll(rulesPath);

            // Find CR025 (Hardcoded Credentials)
            var rule = rules.FirstOrDefault(r => r.RuleId == "CR025");
            Assert.NotNull(rule);

            // Prepare context that triggers CR025
            var code = "string pass = \"Password=SecretPass123\";";
            var lines = code.Split(new[] { '\n' });
            var context = new FileContext
            {
                FilePath    = @"C:\Test\Config.cs",
                FileName    = "Config.cs",
                ProjectName = "TestProject",
                FileType    = "cs",
                RawContent  = code,
                Lines       = lines
            };

            // Act
            var issues = rule.Analyze(context);

            // Assert
            Assert.NotEmpty(issues);
            var issue = issues.First();
            Assert.Equal("CR025", issue.RuleId);
            Assert.Equal(rule.SuggestedFix, issue.SuggestedFix);
            Assert.Equal("Fix: Retrieve credentials from WebConfigurationManager.AppSettings[\"SecretKey\"] or a secure vaults service.", issue.SuggestedFix);
            Assert.True(issue.HasSpecificSuggestedFix);

            // Verify fallback rule (e.g. CR001) does not claim to have a specific Suggested Fix
            var fallbackRule = rules.FirstOrDefault(r => r.RuleId == "CR001");
            Assert.NotNull(fallbackRule);
            var fallbackCode = "public class A { public void M() {} }";
            var fallbackContext = new FileContext
            {
                FilePath    = @"C:\Test\A.cs",
                FileName    = "A.cs",
                ProjectName = "TestProject",
                FileType    = "cs",
                RawContent  = fallbackCode,
                Lines       = fallbackCode.Split('\n'),
                SyntaxTree  = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(fallbackCode)
            };
            var fallbackIssues = fallbackRule.Analyze(fallbackContext);
            Assert.NotEmpty(fallbackIssues);
            var fbIssue = fallbackIssues.First();
            Assert.False(fbIssue.HasSpecificSuggestedFix);
        }
    }
}
