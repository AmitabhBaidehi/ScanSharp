using ScanSharp.Core.Models;
using ScanSharp.Core.Rules;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Rules
{
    public class ProfileTests
    {
        [Fact]
        public void Profile_SaveAndLoad_RoundTrip()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempDir);

            try
            {
                var profile = new ProfileModel
                {
                    ProfileName = "Test Profile",
                    EnabledRuleIds = new HashSet<string> { "CR001", "CR002" },
                    CreatedDate = DateTime.UtcNow
                };

                // Save profile to json
                string filePath = Path.Combine(tempDir, "Test Profile.json");
                string json = Newtonsoft.Json.JsonConvert.SerializeObject(profile);
                File.WriteAllText(filePath, json);

                // Load profile from json
                string loadedJson = File.ReadAllText(filePath);
                var loadedProfile = Newtonsoft.Json.JsonConvert.DeserializeObject<ProfileModel>(loadedJson);

                Assert.NotNull(loadedProfile);
                Assert.Equal("Test Profile", loadedProfile.ProfileName);
                Assert.Contains("CR001", loadedProfile.EnabledRuleIds);
                Assert.Contains("CR002", loadedProfile.EnabledRuleIds);
                Assert.Equal(2, loadedProfile.EnabledRuleIds.Count);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void RuleEngine_ShouldRespect_ActiveProfileRuleIds()
        {
            // Setup a couple of dummy rules
            var rule1 = new DummyRule("CR001", "CategoryA", true);
            var rule2 = new DummyRule("CR002", "CategoryA", true);
            var rules = new List<ICodeReviewRule> { rule1, rule2 };

            var engine = new RuleEngine(rules);
            
            // Set profile to only rule1
            engine.ActiveProfileRuleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CR001" };

            var context = new FileContext
            {
                FilePath = "test.cs",
                FileName = "test.cs",
                FileType = "cs"
            };

            var issues = engine.Execute(context);

            // Rule 1 should execute, Rule 2 should be skipped
            Assert.Single(issues);
            Assert.Equal("CR001", issues[0].RuleId);

            // Switching back to "All Rules" (ActiveProfileRuleIds = null) should run both
            engine.ActiveProfileRuleIds = null;
            var allIssues = engine.Execute(context);
            Assert.Equal(2, allIssues.Count);
            Assert.Contains(allIssues, i => i.RuleId == "CR001");
            Assert.Contains(allIssues, i => i.RuleId == "CR002");
        }

        [Fact]
        public void RuleEngine_ShouldSkipGracefully_WhenProfileReferencesNonExistentRuleId()
        {
            var rule1 = new DummyRule("CR001", "CategoryA", true);
            var rules = new List<ICodeReviewRule> { rule1 };

            var engine = new RuleEngine(rules);

            // Profile references an invalid rule ID "CR999" and valid rule ID "CR001"
            engine.ActiveProfileRuleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CR001", "CR999" };

            var context = new FileContext
            {
                FilePath = "test.cs",
                FileName = "test.cs",
                FileType = "cs"
            };

            var issues = engine.Execute(context);

            // Should successfully execute Rule 1 and ignore "CR999" gracefully without crashing
            Assert.Single(issues);
            Assert.Equal("CR001", issues[0].RuleId);
        }

        [Fact]
        public async System.Threading.Tasks.Task Profile_RulesFiltering_ScanCounts()
        {
            var rulesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
            
            // 1. Scan with All Rules
            ScannerFactory.ActiveProfile = null;
            var scannerAll = ScannerFactory.CreateDefault(rulesPath);
            var rootDir = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", ".."));
            var solutionModel = await scannerAll.ScanFolderAsync(rootDir);
            var resultAll = await scannerAll.ScanAsync(solutionModel, new Progress<ScanProgressReport>(_ => {}));

            int unfilteredCount = resultAll.Issues.Count;
            Assert.True(unfilteredCount > 0);

            // 2. Scan with EXACTLY 5 rules enabled
            var activeProfile = new ProfileModel
            {
                ProfileName = "Manual Verification Profile",
                EnabledRuleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "CR001", "CR002", "CR003", "CR004", "CR005"
                }
            };
            ScannerFactory.ActiveProfile = activeProfile;
            var scannerFiltered = ScannerFactory.CreateDefault(rulesPath);
            var resultFiltered = await scannerFiltered.ScanAsync(solutionModel, new Progress<ScanProgressReport>(_ => {}));

            int filteredCount = resultFiltered.Issues.Count;
            Assert.True(filteredCount > 0);
            Assert.True(filteredCount < unfilteredCount);

            foreach (var issue in resultFiltered.Issues)
            {
                Assert.Contains(issue.RuleId, activeProfile.EnabledRuleIds);
            }

            // Reset active profile
            ScannerFactory.ActiveProfile = null;
        }

        private class DummyRule : ICodeReviewRule
        {
            public string RuleId { get; }
            public string Category { get; }
            public Severity Severity => Severity.Medium;
            public string Title => "Description";
            public string Description => "Description";
            public string Recommendation => "Recommendation";
            public bool IsEnabled { get; set; }
            public string SuggestedFix { get; set; }
            public bool HasSpecificSuggestedFix => false;
            public string FixExample => null;

            public DummyRule(string id, string category, bool enabled)
            {
                RuleId = id;
                Category = category;
                IsEnabled = enabled;
            }

            public bool AppliesTo(string fileType) => true;

            public List<CodeIssue> Analyze(FileContext context)
            {
                return new List<CodeIssue>
                {
                    new CodeIssue
                    {
                        RuleId = RuleId,
                        Description = Description,
                        Recommendation = Recommendation,
                        Severity = Severity,
                        FilePath = context.FilePath,
                        LineNumber = 1,
                        SuggestedFix = SuggestedFix
                    }
                };
            }
        }
        [Fact]
        public void ScannerFactory_GetRulesJsonPath_ResolvesToAppDataAndCopiesDefault()
        {
            var rulesPath = ScannerFactory.GetRulesJsonPath();
            Assert.NotEmpty(rulesPath);
            Assert.True(File.Exists(rulesPath));
            Assert.Contains("AppData", rulesPath);
        }

        [Fact]
        public void RuleLoader_LoadsCustomRegexRuleDynamically()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempDir);
            try
            {
                var rulesJsonPath = Path.Combine(tempDir, "rules.json");
                var config = new
                {
                    Rules = new[]
                    {
                        new {
                            RuleId = "CUSTOM_TODO",
                            Category = "Security",
                            Severity = "Medium",
                            Description = "Catch custom TODO comments",
                            Recommendation = "Review custom TODO comments",
                            Pattern = "CUSTOM-TODO:\\s*\\w+",
                            Enabled = true,
                            FixExample = ""
                        }
                    }
                };
                File.WriteAllText(rulesJsonPath, Newtonsoft.Json.JsonConvert.SerializeObject(config));

                var ruleLoader = new RuleLoader();
                var rules = ruleLoader.LoadAll(rulesJsonPath);

                var customRule = rules.FirstOrDefault(r => r.RuleId == "CUSTOM_TODO");
                Assert.NotNull(customRule);
                Assert.True(customRule.IsEnabled);
                Assert.Equal("CUSTOM_TODO", customRule.RuleId);
                Assert.Equal("Security", customRule.Category);
                Assert.Equal(Severity.Medium, customRule.Severity);

                // Verify it actually executes
                var fileContext = new FileContext
                {
                    FilePath = "test.cs",
                    RawContent = "// CUSTOM-TODO: fix this immediately\n",
                    FileType = "cs",
                    Lines = new[] { "// CUSTOM-TODO: fix this immediately" }
                };
                var issues = customRule.Analyze(fileContext);
                Assert.Single(issues);
                Assert.Equal("CUSTOM_TODO", issues[0].RuleId);
                Assert.Equal(1, issues[0].LineNumber);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}
