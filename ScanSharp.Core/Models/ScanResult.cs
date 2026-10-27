using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Records an error that occurred during scanning of a specific file or rule,
    /// allowing the scan to continue while preserving error details for reporting.
    /// </summary>
    public class ScanError
    {
        /// <summary>Gets or sets the absolute path of the file where the error occurred.</summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>Gets or sets the error message text.</summary>
        public string ErrorMessage { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the rule identifier that caused the error.
        /// Null if the error is not rule-specific (e.g. file read failure).
        /// </summary>
        public string RuleId { get; set; }
    }

    /// <summary>
    /// The complete output of a scan operation, aggregating all issues detected,
    /// errors encountered, summary statistics, quality score, and timing information.
    /// </summary>
    public class ScanResult
    {
        /// <summary>Gets or sets the solution model that was scanned.</summary>
        public SolutionModel Solution { get; set; } = new SolutionModel();

        /// <summary>Shortcut to get/set the solution name in the attached Solution model.</summary>
        public string SolutionName 
        { 
            get => Solution?.SolutionName ?? string.Empty;
            set { if (Solution == null) Solution = new SolutionModel(); Solution.SolutionName = value; }
        }
        
        /// <summary>Shortcut to projects list.</summary>
        public List<ProjectModel> Projects 
        {
            get => Solution?.Projects ?? new List<ProjectModel>();
            set { if (Solution == null) Solution = new SolutionModel(); Solution.Projects = value; }
        }

        /// <summary>Gets or sets the complete list of code issues detected across all files.</summary>
        public List<CodeIssue> Issues { get; set; } = new List<CodeIssue>();

        /// <summary>Gets or sets the list of errors encountered during the scan.</summary>
        public List<ScanError> Errors { get; set; } = new List<ScanError>();

        /// <summary>Gets or sets the aggregated scan statistics.</summary>
        public ScanSummary Summary { get; set; } = new ScanSummary();

        /// <summary>Gets or sets the calculated quality score for the scanned solution.</summary>
        public QualityScore Score { get; set; } = new QualityScore();

        /// <summary>Gets or sets how long the scan took to complete.</summary>
        public TimeSpan ScanDuration { get; set; }

        /// <summary>Gets or sets the date and time when the scan was performed.</summary>
        public DateTime ScanDate { get; set; }

        /// <summary>Gets all issues classified as security issues.</summary>
        public IEnumerable<CodeIssue> SecurityIssues =>
            Issues.Where(i => i.IssueType == IssueTypeConstants.Security);

        /// <summary>Gets all issues classified as performance issues.</summary>
        public IEnumerable<CodeIssue> PerformanceIssues =>
            Issues.Where(i => i.IssueType == IssueTypeConstants.Performance);

        /// <summary>Gets all issues classified as documentation issues.</summary>
        public IEnumerable<CodeIssue> DocumentationIssues =>
            Issues.Where(i => i.IssueType == IssueTypeConstants.Documentation);

        /// <summary>Gets all issues classified as code quality issues.</summary>
        public IEnumerable<CodeIssue> CodeQualityIssues =>
            Issues.Where(i => i.IssueType == IssueTypeConstants.CodeQuality);

        /// <summary>Gets or sets the duplicate code blocks detected in C# files.</summary>
        public List<DuplicateBlockResult> DuplicateBlocks { get; set; } = new List<DuplicateBlockResult>();

        /// <summary>Gets or sets the execution telemetry for every rule evaluated during the scan.</summary>
        public List<RuleExecutionTelemetry> RuleTelemetry { get; set; } = new List<RuleExecutionTelemetry>();
    }

    /// <summary>
    /// Constants for issue type string values to avoid magic strings throughout the codebase.
    /// </summary>
    public static class IssueTypeConstants
    {
        /// <summary>Security vulnerability category.</summary>
        public const string Security = "Security";

        /// <summary>Performance problem category.</summary>
        public const string Performance = "Performance";

        /// <summary>Documentation gap category.</summary>
        public const string Documentation = "Documentation";

        /// <summary>General code quality category (naming, complexity, dead code).</summary>
        public const string CodeQuality = "CodeQuality";

        /// <summary>Naming convention violation category.</summary>
        public const string Naming = "Naming";

        /// <summary>Method/class complexity category.</summary>
        public const string Complexity = "Complexity";

        /// <summary>Dead or commented-out code category.</summary>
        public const string DeadCode = "DeadCode";

        /// <summary>ASP.NET WebForms specific issues.</summary>
        public const string AspNet = "AspNet";

        /// <summary>SharePoint specific issues.</summary>
        public const string SharePoint = "SharePoint";

        /// <summary>JavaScript specific issues.</summary>
        public const string JavaScript = "JavaScript";

        /// <summary>CSS specific issues.</summary>
        public const string Css = "Css";

        /// <summary>Configuration file issues.</summary>
        public const string Config = "Config";
    }
}
