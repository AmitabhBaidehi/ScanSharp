using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Rules;
using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScanSharp.Core.Scanner
{
    /// <summary>
    /// Factory for instantiating the default SolutionScanner.
    /// Manages session-level active profiles and example profile seeding.
    /// </summary>
    public static class ScannerFactory
    {
        /// <summary>
        /// Gets or sets the active rule profile for the scanning session.
        /// </summary>
        public static ProfileModel ActiveProfile { get; set; }

        /// <summary>
        /// Gets the path to the user's AppData directory for profiles.
        /// </summary>
        public static string GetProfilesDirectory()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "ScanSharp", "profiles");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return dir;
        }

        /// <summary>
        /// Gets the path to the user's AppData directory for rules.json, copying default if not present.
        /// </summary>
        public static string GetRulesJsonPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "ScanSharp");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string rulesPath = Path.Combine(dir, "rules.json");
            string defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");

            if (File.Exists(defaultPath))
            {
                if (!File.Exists(rulesPath) || new FileInfo(defaultPath).Length > new FileInfo(rulesPath).Length)
                {
                    try { File.Copy(defaultPath, rulesPath, true); } catch { }
                }
            }
            return File.Exists(rulesPath) ? rulesPath : defaultPath;
        }

        public static string GetSqlRulesJsonPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "ScanSharp");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string sqlRulesPath = Path.Combine(dir, "sql-rules.json");
            string defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "sql-rules.json");

            if (File.Exists(defaultPath))
            {
                if (!File.Exists(sqlRulesPath) || new FileInfo(defaultPath).Length > new FileInfo(sqlRulesPath).Length)
                {
                    try { File.Copy(defaultPath, sqlRulesPath, true); } catch { }
                }
            }
            return File.Exists(sqlRulesPath) ? sqlRulesPath : defaultPath;
        }

        public static SolutionScanner CreateDefault(string customRulesPath = null)
        {
            var ruleLoader = new RuleLoader();
            string rulesPath = customRulesPath;

            if (string.IsNullOrEmpty(rulesPath))
            {
                rulesPath = System.Environment.GetEnvironmentVariable("SCANSHARP_RULES_PATH");
            }

            if (string.IsNullOrEmpty(rulesPath))
            {
                try
                {
                    rulesPath = System.Configuration.ConfigurationManager.AppSettings["RulesPath"];
                }
                catch
                {
                    // Fail-safe if System.Configuration is not referenced or accessible
                }
            }

            if (string.IsNullOrEmpty(rulesPath))
            {
                rulesPath = GetRulesJsonPath();
            }

            // Seed example profiles in AppData directory
            string profilesDir = GetProfilesDirectory();
            SeedExampleProfiles(profilesDir, rulesPath);

            var rules = ruleLoader.LoadAll(rulesPath);
            var engine = new RuleEngine(rules);

            // Apply active profile if one is loaded
            if (ActiveProfile != null)
            {
                engine.ActiveProfileRuleIds = ActiveProfile.EnabledRuleIds;
            }

            var analyzers = new Dictionary<string, IFileAnalyzer>
            {
                { FileTypeTokens.CSharp, new CSharpFileAnalyzer() },
                { FileTypeTokens.Aspx,   new AspxFileAnalyzer()   },
                { FileTypeTokens.Js,     new JavaScriptFileAnalyzer() },
                { FileTypeTokens.Css,    new CssFileAnalyzer()    },
                { FileTypeTokens.Config, new ConfigFileAnalyzer() }
            };

            return new SolutionScanner(engine, analyzers);
        }

        public static void SeedExampleProfiles(string profilesDir, string rulesPath)
        {
            try
            {
                if (!Directory.Exists(profilesDir))
                {
                    Directory.CreateDirectory(profilesDir);
                }

                // Load all C# rules
                var ruleLoader = new RuleLoader();
                var csharpRules = File.Exists(rulesPath) ? ruleLoader.LoadAll(rulesPath) : new List<ScanSharp.Core.Rules.ICodeReviewRule>();

                // Load all SQL rules
                var sqlRuleIds = new List<string>();
                string sqlRulesPath = GetSqlRulesJsonPath();
                if (File.Exists(sqlRulesPath))
                {
                    try
                    {
                        string json = File.ReadAllText(sqlRulesPath);
                        var sqlList = Newtonsoft.Json.JsonConvert.DeserializeObject<List<SqlRuleConfigItem>>(json);
                        if (sqlList != null)
                        {
                            sqlRuleIds.AddRange(sqlList.Select(s => s.RuleId));
                        }
                    }
                    catch { }
                }

                var allRuleIds = csharpRules.Select(r => r.RuleId).Concat(sqlRuleIds).ToList();

                void CreateProfileIfMissing(string name, IEnumerable<string> ruleIds)
                {
                    string filePath = Path.Combine(profilesDir, name + ".json");
                    if (!File.Exists(filePath))
                    {
                        var profile = new ProfileModel
                        {
                            ProfileName = name,
                            EnabledRuleIds = new HashSet<string>(ruleIds, StringComparer.OrdinalIgnoreCase),
                            CreatedDate = DateTime.UtcNow
                        };
                        File.WriteAllText(filePath, Newtonsoft.Json.JsonConvert.SerializeObject(profile, Newtonsoft.Json.Formatting.Indented));
                    }
                }

                // 1. Database & SQL Review Profile
                var dbRuleIds = sqlRuleIds.Concat(csharpRules.Where(r => r.Category == "Security" || r.RuleId == "CR023" || r.RuleId == "CR024" || r.RuleId == "CR057").Select(r => r.RuleId));
                CreateProfileIfMissing("Database & SQL Review", dbRuleIds);

                // 2. SharePoint Enterprise Profile
                var spRuleIds = csharpRules.Where(r => r.Category == "SharePoint" || r.Category == "AspNet" || r.Category == "Config").Select(r => r.RuleId);
                CreateProfileIfMissing("SharePoint Enterprise", spRuleIds);

                // 3. Security & Vulnerability Audit Profile
                var secRuleIds = csharpRules.Where(r => r.Category == "Security" || r.Category == "Config" || r.Category == "Reliability").Select(r => r.RuleId).Concat(sqlRuleIds.Where(id => id.StartsWith("SR", StringComparison.OrdinalIgnoreCase)));
                CreateProfileIfMissing("Security & Vulnerability Audit", secRuleIds);

                // 4. Performance & Memory Optimization Profile
                var perfRuleIds = csharpRules.Where(r => r.Category == "Performance" || r.Category == "AspNet" || r.Category == "CodeQuality").Select(r => r.RuleId).Concat(sqlRuleIds.Where(id => id == "SR001" || id == "SR003" || id == "SR007" || id == "SR008" || id == "SR009" || id == "SR011" || id == "SR012" || id == "SR014" || id == "SR015" || id == "SR017" || id == "SR018" || id == "SR019"));
                CreateProfileIfMissing("Performance & Memory Optimization", perfRuleIds);

                // 5. Code Optimization Profile
                var optRuleIds = csharpRules.Where(r => r.Category == "Performance" || r.Category == "Complexity" || r.Category == "CodeQuality").Select(r => r.RuleId);
                CreateProfileIfMissing("Code Optimization", optRuleIds);

                // 6. Coding Standards & Clean Code Profile
                var stdRuleIds = csharpRules.Where(r => r.Category == "Naming" || r.Category == "Complexity" || r.Category == "Documentation" || r.Category == "CodeQuality" || r.Category == "DeadCode").Select(r => r.RuleId);
                CreateProfileIfMissing("Coding Standards & Clean Code", stdRuleIds);

                // 7. Full Enterprise Audit Profile
                CreateProfileIfMissing("Full Enterprise Audit", allRuleIds);
            }
            catch
            {
                // Fail-safe
            }
        }

        private class SqlRuleConfigItem
        {
            public string RuleId { get; set; }
        }
    }
}

// TRIGGER-CUSTOM-RULE: manual_verify_matching_success

// TRIGGER-CUSTOM-RULE: ui_automation_matching_success

// TRIGGER-CUSTOM-RULE: ui_automation_matching_success
