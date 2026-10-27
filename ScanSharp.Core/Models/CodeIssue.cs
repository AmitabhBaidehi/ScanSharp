using System;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Classifies the severity of a code issue, used for sorting, filtering,
    /// scoring, and PDF report color coding.
    /// </summary>
    public enum Severity
    {
        /// <summary>Security vulnerabilities or issues that must be fixed immediately.</summary>
        Critical,

        /// <summary>Serious issues with significant impact on security or stability.</summary>
        High,

        /// <summary>Issues that should be fixed but do not block release.</summary>
        Medium,

        /// <summary>Minor code quality or style issues.</summary>
        Low,

        /// <summary>Informational suggestions and best-practice reminders.</summary>
        Info
    }

    /// <summary>
    /// Represents a single code issue detected by a rule during scanning.
    /// Contains all metadata needed to render the issue in the UI and PDF report,
    /// including the surrounding code snippet.
    /// </summary>
    public class CodeIssue
    {
        /// <summary>Gets or sets the rule identifier that raised this issue (e.g. "CR023").</summary>
        public string RuleId { get; set; } = string.Empty;

        /// <summary>Gets or sets the file name (no path) where the issue was found.</summary>
        public string FileName { get; set; } = string.Empty;

        /// <summary>Gets or sets the absolute file path where the issue was found.</summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>Gets or sets the project name that owns the affected file.</summary>
        public string ProjectName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name of the method where the issue occurs.
        /// Empty string if the issue is not inside a method.
        /// </summary>
        public string MethodName { get; set; } = string.Empty;

        /// <summary>Gets or sets the 1-based line number within the file where the issue was detected.</summary>
        public int LineNumber { get; set; }

        /// <summary>
        /// Gets or sets the issue category type.
        /// Valid values: "Security", "Performance", "Documentation", "CodeQuality",
        /// "Naming", "Complexity", "DeadCode", "AspNet", "SharePoint", "JavaScript", "Css", "Config".
        /// </summary>
        public string IssueType { get; set; } = string.Empty;

        /// <summary>Gets or sets the severity classification of this issue.</summary>
        public Severity Severity { get; set; }

        /// <summary>Gets or sets the human-readable description of why this is an issue.</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>Gets or sets the actionable recommendation for resolving this issue.</summary>
        public string Recommendation { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the 11-line code snippet surrounding the issue:
        /// 5 lines before the issue line, the issue line, and 5 lines after.
        /// May have fewer entries at file boundaries.
        /// </summary>
        public string[] CodeSnippet { get; set; } = new string[0];

        /// <summary>
        /// Gets or sets the zero-based index within CodeSnippet that corresponds to
        /// the issue line. Normally 5 (the center of 11 lines).
        /// </summary>
        public int SnippetHighlightLine { get; set; } = 5;

        /// <summary>Gets or sets the actionable code fix guidance for this violation.</summary>
        public string SuggestedFix { get; set; } = string.Empty;

        /// <summary>Gets whether this issue has a specific suggested fix distinct from its recommendation.</summary>
        public bool HasSpecificSuggestedFix => 
            !string.IsNullOrEmpty(SuggestedFix) && 
            SuggestedFix != "Fix: " + Recommendation;

        /// <summary>Gets or sets whether this issue is suppressed by comments or config.</summary>
        public bool IsSuppressed { get; set; }

        /// <summary>Gets or sets the rule title/name.</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>Gets or sets the finding confidence level: Confirmed, High, Potential, Review, Informational.</summary>
        public string Confidence { get; set; } = "Confirmed";

        /// <summary>Gets or sets the detection mechanism used (e.g. Roslyn-AST, Pattern-Regex, Context-Aware).</summary>
        public string DetectionType { get; set; } = "Pattern-Regex";

        /// <summary>Gets or sets the name of the containing class, if applicable.</summary>
        public string ClassName { get; set; } = string.Empty;

        /// <summary>Gets or sets the 1-based column number where the issue was detected, or 0 if unavailable.</summary>
        public int ColumnNumber { get; set; }

        /// <summary>Gets or sets detailed SharePoint SE migration impact explanation.</summary>
        public string MigrationImpact { get; set; } = string.Empty;

        /// <summary>Gets or sets the verified official Microsoft documentation reference title.</summary>
        public string OfficialReference { get; set; } = string.Empty;

        /// <summary>Gets or sets the URL to official Microsoft documentation for this rule.</summary>
        public string OfficialReferenceUrl { get; set; } = string.Empty;

        /// <summary>Gets or sets detailed technical evidence explaining why this issue was flagged.</summary>
        public string EvidenceNotes { get; set; } = string.Empty;

        /// <summary>Gets or sets the granular finding subtype (e.g. AmbientContextLeak, UntrustedInputInElevation, etc.).</summary>
        public string FindingSubtype { get; set; } = string.Empty;

        /// <summary>Gets or sets the SharePoint SE platform status (Removed, Unsupported, Deprecated, Supported but discouraged, Supported, Environment-dependent, Review required).</summary>
        public string PlatformStatus { get; set; } = string.Empty;

        /// <summary>Gets or sets the operational impact category (Migration Blocker, High Risk, Runtime Compatibility, Security Risk, Performance / Reliability, Modernization, Informational).</summary>
        public string OperationalImpact { get; set; } = string.Empty;
    }
}
