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

            if (!File.Exists(rulesPath))
            {
                string defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
                if (File.Exists(defaultPath))
                {
                    File.Copy(defaultPath, rulesPath);
                }
            }
            return rulesPath;
        }

        /// <summary>
        /// Gets the path to the user's AppData directory for sql-rules.json, copying default if not present.
        /// </summary>
        public static string GetSqlRulesJsonPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "ScanSharp");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string sqlRulesPath = Path.Combine(dir, "sql-rules.json");

            if (!File.Exists(sqlRulesPath))
            {
                string defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "sql-rules.json");
                if (File.Exists(defaultPath))
                {
                    File.Copy(defaultPath, sqlRulesPath);
                }
            }
            return sqlRulesPath;
        }

        /// <summary>
        /// Creates a SolutionScanner configured with rules loaded from rules.json and
        /// any active profile filters applied.
        /// </summary>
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

                string spPath = Path.Combine(profilesDir, "SharePoint Focus.json");
                string secPath = Path.Combine(profilesDir, "Security Focus.json");

                if (!File.Exists(spPath) || !File.Exists(secPath))
                {
                    var ruleLoader = new RuleLoader();
                    var rules = ruleLoader.LoadAll(rulesPath);

                    if (!File.Exists(spPath))
                    {
                        var spRuleIds = new HashSet<string>(
                            rules.Where(r => string.Equals(r.Category, "SharePoint", StringComparison.OrdinalIgnoreCase))
                                 .Select(r => r.RuleId), StringComparer.OrdinalIgnoreCase);
                        var spProfile = new ProfileModel
                        {
                            ProfileName = "SharePoint Focus",
                            EnabledRuleIds = spRuleIds,
                            CreatedDate = DateTime.UtcNow
                        };
                        File.WriteAllText(spPath, Newtonsoft.Json.JsonConvert.SerializeObject(spProfile, Newtonsoft.Json.Formatting.Indented));
                    }

                    if (!File.Exists(secPath))
                    {
                        var secRuleIds = new HashSet<string>(
                            rules.Where(r => string.Equals(r.Category, "Security", StringComparison.OrdinalIgnoreCase))
                                 .Select(r => r.RuleId), StringComparer.OrdinalIgnoreCase);
                        var secProfile = new ProfileModel
                        {
                            ProfileName = "Security Focus",
                            EnabledRuleIds = secRuleIds,
                            CreatedDate = DateTime.UtcNow
                        };
                        File.WriteAllText(secPath, Newtonsoft.Json.JsonConvert.SerializeObject(secProfile, Newtonsoft.Json.Formatting.Indented));
                    }
                }
            }
            catch
            {
                // Fail-safe
            }
        }
    }
}

// TRIGGER-CUSTOM-RULE: manual_verify_matching_success

// TRIGGER-CUSTOM-RULE: ui_automation_matching_success

// TRIGGER-CUSTOM-RULE: ui_automation_matching_success
