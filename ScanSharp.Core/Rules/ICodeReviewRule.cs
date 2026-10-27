using ScanSharp.Core.Models;
using System.Collections.Generic;

namespace ScanSharp.Core.Rules
{
    /// <summary>
    /// Contract that every code review rule must implement.
    /// Rules are discovered via reflection and configured via rules.json.
    /// Each rule is responsible for its own file-type filtering and issue detection.
    /// </summary>
    public interface ICodeReviewRule
    {
        /// <summary>
        /// Gets the unique rule identifier (e.g. "CR001").
        /// Must match the RuleId defined in rules.json.
        /// </summary>
        string RuleId { get; }

        /// <summary>Gets the canonical rule title or display name.</summary>
        string Title { get; }

        /// <summary>Gets a short human-readable description of what this rule checks.</summary>
        string Description { get; }

        /// <summary>
        /// Gets the category this rule belongs to.
        /// Values: "Documentation", "DeadCode", "Naming", "Complexity",
        /// "Security", "Performance", "AspNet", "SharePoint", "JavaScript", "Css", "Config".
        /// </summary>
        string Category { get; }

        /// <summary>Gets the default severity of issues raised by this rule.</summary>
        Severity Severity { get; }

        /// <summary>
        /// Gets or sets whether this rule is active.
        /// Set by RuleLoader from rules.json configuration.
        /// </summary>
        bool IsEnabled { get; set; }

        /// <summary>
        /// Analyzes the provided file context and returns all issues detected.
        /// Must never throw — handle all exceptions internally and return
        /// an empty list on failure.
        /// </summary>
        /// <param name="context">The file context containing raw content and Roslyn artifacts.</param>
        /// <returns>A list of detected code issues, or an empty list if none found.</returns>
        List<CodeIssue> Analyze(FileContext context);

        /// <summary>
        /// Determines whether this rule applies to the given file type.
        /// Called by RuleEngine before invoking Analyze.
        /// </summary>
        /// <param name="fileType">The file type token: "cs", "aspx", "js", "css", "config", "xml".</param>
        /// <returns>True if this rule should run against the given file type.</returns>
        bool AppliesTo(string fileType);

        /// <summary>Gets or sets the quick-fix suggestion string.</summary>
        string SuggestedFix { get; set; }
    }
}
