using Newtonsoft.Json;
using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Data transfer object representing a single SharePoint 2016 to SE migration rule in sp2016-se-rules.json.
    /// </summary>
    public class SPMigrationRuleModel
    {
        [JsonProperty("RuleId")]
        public string RuleId { get; set; } = string.Empty;

        [JsonProperty("Category")]
        public string Category { get; set; } = "General";

        [JsonProperty("Severity")]
        public string Severity { get; set; } = "Medium";

        [JsonProperty("Title")]
        public string Title { get; set; } = string.Empty;

        [JsonProperty("Description")]
        public string Description { get; set; } = string.Empty;

        [JsonProperty("Recommendation")]
        public string Recommendation { get; set; } = string.Empty;

        [JsonProperty("Pattern")]
        public string Pattern { get; set; } = string.Empty;

        [JsonProperty("BaseEffortHours")]
        public double BaseEffortHours { get; set; } = 4.0;

        [JsonProperty("EffortPerViolationHours")]
        public double EffortPerViolationHours { get; set; } = 0.5;

        [JsonProperty("FixExample")]
        public string FixExample { get; set; } = string.Empty;

        [JsonProperty("FileTypes")]
        public List<string> FileTypes { get; set; } = new List<string>();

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

    /// <summary>
    /// Root configuration container for sp2016-se-rules.json.
    /// </summary>
    public class SPMigrationRulesConfiguration
    {
        [JsonProperty("schemaVersion")]
        public string SchemaVersion { get; set; } = "1.0";

        [JsonProperty("Rules")]
        public List<SPMigrationRuleModel> Rules { get; set; } = new List<SPMigrationRuleModel>();
    }
}
