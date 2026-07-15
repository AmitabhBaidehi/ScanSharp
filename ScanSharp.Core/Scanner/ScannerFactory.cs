using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Rules;
using System.Collections.Generic;

namespace ScanSharp.Core.Scanner
{
    public static class ScannerFactory
    {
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
                // Path relative to the executable fallback
                rulesPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
            }

            var rules = ruleLoader.LoadAll(rulesPath);
            var engine = new RuleEngine(rules);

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
    }
}
