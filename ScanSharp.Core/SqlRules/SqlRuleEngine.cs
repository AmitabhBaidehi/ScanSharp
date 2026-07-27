using Microsoft.SqlServer.TransactSql.ScriptDom;
using Newtonsoft.Json;
using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ScanSharp.Core.SqlRules
{
    /// <summary>
    /// Executes registered SQL review rules against parsed T-SQL scripts.
    /// </summary>
    public class SqlRuleEngine
    {
        private readonly List<ISqlReviewRule> _rules;

        /// <summary>
        /// Instantiates a new SqlRuleEngine and loads configurations.
        /// </summary>
        public SqlRuleEngine(string sqlRulesJsonPath = null)
        {
            if (string.IsNullOrEmpty(sqlRulesJsonPath))
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                sqlRulesJsonPath = Path.Combine(baseDir, "resources", "sql-rules.json");
            }

            _rules = LoadRules(sqlRulesJsonPath);
        }

        /// <summary>
        /// Discovered and configured rules.
        /// </summary>
        public List<ISqlReviewRule> Rules => _rules;

        /// <summary>
        /// Parses raw SQL text and executes all active rules against the AST.
        /// </summary>
        public List<CodeIssue> AnalyzeSql(string sqlText, string objectName, TSqlParser parser, ScanSharp.Core.Models.Database.DatabaseModel dbModel = null, HashSet<string> enabledCategories = null)
        {
            var issues = new List<CodeIssue>();
            if (string.IsNullOrWhiteSpace(sqlText)) return issues;

            IList<ParseError> errors;
            using (var reader = new StringReader(sqlText))
            {
                var fragment = parser.Parse(reader, out errors);
                if (errors.Count > 0)
                {
                    foreach (var err in errors)
                    {
                        issues.Add(new CodeIssue
                        {
                            RuleId = "SR000",
                            FileName = objectName,
                            FilePath = objectName,
                            ProjectName = "Database",
                            LineNumber = err.Line,
                            IssueType = "Syntax",
                            Severity = Severity.Critical,
                            Description = $"SQL Parse Error: {err.Message}",
                            Recommendation = "Fix T-SQL syntax error.",
                            SuggestedFix = "Fix syntax error.",
                            CodeSnippet = new[] { err.Message },
                            SnippetHighlightLine = 0
                        });
                    }
                    return issues;
                }

                var activeRules = _rules.Where(r => r.IsEnabled);
                if (enabledCategories != null && enabledCategories.Count > 0)
                {
                    activeRules = activeRules.Where(r => enabledCategories.Contains(r.Category));
                }

                foreach (var rule in activeRules)
                {
                    try
                    {
                        var ruleIssues = rule.Analyze(fragment, sqlText, objectName, dbModel);
                        if (ruleIssues != null)
                        {
                            issues.AddRange(ruleIssues);
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Trace.WriteLine($"Error running SQL rule {rule.RuleId}: {ex.Message}");
                    }
                }
            }

            return issues;
        }

        private List<ISqlReviewRule> LoadRules(string jsonPath)
        {
            var discovered = DiscoverRules();
            if (!File.Exists(jsonPath))
            {
                System.Diagnostics.Trace.WriteLine($"sql-rules.json not found at: {jsonPath}. Using defaults.");
                return discovered;
            }

            try
            {
                var json = File.ReadAllText(jsonPath);
                var configList = JsonConvert.DeserializeObject<List<SqlRuleConfig>>(json);
                if (configList != null)
                {
                    var configMap = configList.ToDictionary(c => c.RuleId, c => c, StringComparer.OrdinalIgnoreCase);
                    foreach (var r in discovered)
                    {
                        if (configMap.TryGetValue(r.RuleId, out var cfg))
                        {
                            r.IsEnabled = cfg.Enabled ?? true;
                            r.SuggestedFix = cfg.FixExample;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"Error loading sql-rules.json: {ex.Message}");
            }

            return discovered;
        }

        private List<ISqlReviewRule> DiscoverRules()
        {
            var list = new List<ISqlReviewRule>();
            var ruleTypes = Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => typeof(ISqlReviewRule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

            foreach (var type in ruleTypes)
            {
                try
                {
                    if (Activator.CreateInstance(type) is ISqlReviewRule rule)
                    {
                        list.Add(rule);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.WriteLine($"Failed to instantiate rule {type.Name}: {ex.Message}");
                }
            }

            return list;
        }

        private class SqlRuleConfig
        {
            public string RuleId { get; set; }
            public bool? Enabled { get; set; } = true;
            public string FixExample { get; set; }
        }
    }
}
