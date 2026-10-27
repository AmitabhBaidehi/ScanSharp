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

            string jsonContent;
            using (var fs = new FileStream(rulesJsonPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs))
            {
                jsonContent = sr.ReadToEnd();
            }

            var config = JsonConvert.DeserializeObject<RulesConfiguration>(jsonContent)
                         ?? throw new InvalidOperationException("rules.json is empty or invalid.");

            var configMap = config.Rules.ToDictionary(
                r => r.RuleId,
                r => r,
                StringComparer.OrdinalIgnoreCase);

            var ruleInstances = DiscoverRuleInstances()
                .Where(r => configMap.ContainsKey(r.RuleId))
                .ToList();

            foreach (var rule in ruleInstances)
            {
                var cfg = configMap[rule.RuleId];
                rule.IsEnabled = cfg.Enabled;
                rule.SuggestedFix = cfg.FixExample;

                if (!string.IsNullOrWhiteSpace(cfg.Severity))
                {
                    Severity parsedSeverity;
                    if (Enum.TryParse(cfg.Severity, true, out parsedSeverity))
                    {
                        System.Diagnostics.Debug.WriteLine(
                            $"[RuleLoader] {rule.RuleId} config severity: {parsedSeverity}");
                    }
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
                    customRule.SetTitle(!string.IsNullOrWhiteSpace(cfg.Title) ? cfg.Title : cfg.Description);
                    customRule.SetCategory(string.IsNullOrWhiteSpace(cfg.Category) ? "Security" : cfg.Category);
                    customRule.Pattern = cfg.Pattern;
                    customRule.Message = cfg.Recommendation;
                    customRule.IsEnabled = cfg.Enabled;
                    customRule.SuggestedFix = cfg.FixExample;
                    customRule.TargetFileTypes = cfg.FileTypes ?? new List<string>();
                    customRule.BaseEffortHours = cfg.BaseEffortHours;
                    customRule.EffortPerViolationHours = cfg.EffortPerViolationHours;
                    customRule.SetOfficialReference(cfg.OfficialReference ?? string.Empty);
                    customRule.SetOfficialReferenceUrl(cfg.OfficialReferenceUrl ?? string.Empty);
                    customRule.SetPlatformStatus(!string.IsNullOrWhiteSpace(cfg.PlatformStatus) ? cfg.PlatformStatus : "Supported");
                    customRule.SetOperationalImpact(!string.IsNullOrWhiteSpace(cfg.OperationalImpact) ? cfg.OperationalImpact : "Modernization");
                    customRule.EvidenceNotes = cfg.EvidenceNotes ?? string.Empty;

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

        private class RulesConfiguration
        {
            [JsonProperty("Rules")]
            public List<RuleConfig> Rules { get; set; } = new List<RuleConfig>();
        }

        private class RuleConfig
        {
            [JsonProperty("RuleId")]
            public string RuleId { get; set; } = string.Empty;

            [JsonProperty("Title")]
            public string Title { get; set; } = string.Empty;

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

            [JsonProperty("FileTypes")]
            public List<string> FileTypes { get; set; } = new List<string>();

            [JsonProperty("BaseEffortHours")]
            public double BaseEffortHours { get; set; } = 4.0;

            [JsonProperty("EffortPerViolationHours")]
            public double EffortPerViolationHours { get; set; } = 0.5;

            [JsonProperty("Enabled")]
            public bool Enabled { get; set; } = true;

            [JsonProperty("OfficialReference")]
            public string OfficialReference { get; set; } = string.Empty;

            [JsonProperty("OfficialReferenceUrl")]
            public string OfficialReferenceUrl { get; set; } = string.Empty;

            [JsonProperty("PlatformStatus")]
            public string PlatformStatus { get; set; } = "Supported";

            [JsonProperty("OperationalImpact")]
            public string OperationalImpact { get; set; } = "Modernization";

            [JsonProperty("DetectionLimitations")]
            public string DetectionLimitations { get; set; } = string.Empty;

            [JsonProperty("EvidenceNotes")]
            public string EvidenceNotes { get; set; } = string.Empty;
        }
    }
}
