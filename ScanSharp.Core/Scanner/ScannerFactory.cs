using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Rules;
using System.Collections.Generic;

namespace ScanSharp.Core.Scanner
{
    public static class ScannerFactory
    {
        public static SolutionScanner CreateDefault()
        {
            var ruleLoader = new RuleLoader();
            // Path relative to the executable
            string rulesPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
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
