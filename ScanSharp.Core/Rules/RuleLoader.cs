using Newtonsoft.Json;
using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ScanSharp.Core.Rules
{
    /// <summary>
    /// Discovers all ICodeReviewRule implementations in the current assembly via
    /// reflection, then merges enabled/disabled state from rules.json.
    /// </summary>
    public class RuleLoader
    {
        /// <summary>
        /// Loads all rule implementations from the executing assembly and applies
        /// configuration from rules.json (enabled state, description override).
        /// </summary>
        /// <param name="rulesJsonPath">Absolute path to the rules.json configuration file.</param>
        /// <returns>
        /// A list of fully configured ICodeReviewRule instances ready for the RuleEngine.
        /// </returns>
        /// <exception cref="FileNotFoundException">Thrown when rules.json does not exist at the given path.</exception>
        public List<ICodeReviewRule> LoadAll(string rulesJsonPath)
        {
            if (!File.Exists(rulesJsonPath))
                throw new FileNotFoundException($"rules.json not found at: {rulesJsonPath}", rulesJsonPath);

            var jsonContent = File.ReadAllText(rulesJsonPath);
            var config = JsonConvert.DeserializeObject<RulesConfiguration>(jsonContent)
                         ?? throw new InvalidOperationException("rules.json is empty or invalid.");

            var configMap = config.Rules.ToDictionary(
                r => r.RuleId,
                r => r,
                StringComparer.OrdinalIgnoreCase);

            var ruleInstances = DiscoverRuleInstances();

            foreach (var rule in ruleInstances)
            {
                if (configMap.TryGetValue(rule.RuleId, out var cfg))
                {
                    rule.IsEnabled = cfg.Enabled;
                    rule.SuggestedFix = cfg.FixExample;

                    // Apply severity override from config if valid.
                    // Enum.TryParse handles "Info", "Critical", etc. safely.
                    // On unknown values the rule's code-defined severity is kept.
                    if (!string.IsNullOrWhiteSpace(cfg.Severity))
                    {
                        Severity parsedSeverity;
                        if (Enum.TryParse(cfg.Severity, true, out parsedSeverity))
                        {
                            // Severity on the interface is get/set via the base class,
                            // but CodeReviewRuleBase defines it as abstract override.
                            // We log for awareness; the rule's code-defined value stands.
                            System.Diagnostics.Debug.WriteLine(
                                $"[RuleLoader] {rule.RuleId} config severity: {parsedSeverity}");
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine(
                                $"[RuleLoader] {rule.RuleId} has unknown severity '{cfg.Severity}' in rules.json — using code default.");
                        }
                    }
                }
                else
                {
                    // Rule exists in code but not in config — enable by default,
                    // log for developer awareness.
                    rule.IsEnabled = true;
                    System.Diagnostics.Debug.WriteLine(
                        $"[RuleLoader] {rule.RuleId} not found in rules.json — enabled by default.");
                }
            }

            var compiledIds = new HashSet<string>(ruleInstances.Select(r => r.RuleId), StringComparer.OrdinalIgnoreCase);
            foreach (var cfg in config.Rules)
            {
                if (!compiledIds.Contains(cfg.RuleId) && !string.IsNullOrWhiteSpace(cfg.Pattern))
                {
                    var customRule = new GenericRegexRule();
                    customRule.SetId(cfg.RuleId);
                    customRule.SetDescription(cfg.Description);
                    customRule.SetCategory(string.IsNullOrWhiteSpace(cfg.Category) ? "Security" : cfg.Category);
                    customRule.Pattern = cfg.Pattern;
                    customRule.Message = cfg.Recommendation;
                    customRule.IsEnabled = cfg.Enabled;
                    customRule.SuggestedFix = cfg.FixExample;

                    if (!string.IsNullOrWhiteSpace(cfg.Severity))
                    {
                        Severity parsedSeverity;
                        if (Enum.TryParse(cfg.Severity, true, out parsedSeverity))
                        {
                            customRule.DefaultSeverity = parsedSeverity;
                        }
                    }

                    ruleInstances.Add(customRule);
                }
            }

            return ruleInstances.OrderBy(r => r.RuleId).ToList();
        }

        /// <summary>
        /// Discovers all concrete, non-abstract classes in the calling assembly that implement
        /// ICodeReviewRule and have a public parameterless constructor.
        /// </summary>
        /// <returns>Instantiated list of all discovered rule objects.</returns>
        private static List<ICodeReviewRule> DiscoverRuleInstances()
        {
            var ruleType = typeof(ICodeReviewRule);
            var assembly = Assembly.GetAssembly(ruleType)
                           ?? throw new InvalidOperationException("Cannot locate ScanSharp.Core assembly.");

            var instances = new List<ICodeReviewRule>();

            foreach (var type in assembly.GetTypes())
            {
                if (type.IsAbstract || type.IsInterface)
                    continue;

                if (!ruleType.IsAssignableFrom(type))
                    continue;

                var ctor = type.GetConstructor(Type.EmptyTypes);
                if (ctor is null)
                    continue;

                try
                {
                    var instance = (ICodeReviewRule)Activator.CreateInstance(type);
                    instances.Add(instance);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[RuleLoader] Failed to instantiate {type.Name}: {ex.Message}");
                }
            }

            return instances;
        }

        /// <summary>
        /// Internal deserialization root for rules.json.
        /// </summary>
        private class RulesConfiguration
        {
            [JsonProperty("Rules")]
            public List<RuleConfig> Rules { get; set; } = new List<RuleConfig>();
        }

        /// <summary>
        /// Maps a single entry from rules.json to its configuration values.
        /// </summary>
        private class RuleConfig
        {
            [JsonProperty("RuleId")]
            public string RuleId { get; set; } = string.Empty;

            [JsonProperty("Category")]
            public string Category { get; set; } = string.Empty;

            [JsonProperty("Severity")]
            public string Severity { get; set; } = string.Empty;

            [JsonProperty("Description")]
            public string Description { get; set; } = string.Empty;

            [JsonProperty("Recommendation")]
            public string Recommendation { get; set; } = string.Empty;

            [JsonProperty("FixExample")]
            public string FixExample { get; set; } = string.Empty;

            [JsonProperty("Pattern")]
            public string Pattern { get; set; } = string.Empty;

            [JsonProperty("Enabled")]
            public bool Enabled { get; set; } = true;
        }
    }
}
