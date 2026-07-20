using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using ScanSharp.Core.Models.Database;
using System.Collections.Generic;

namespace ScanSharp.Core.SqlRules
{
    /// <summary>
    /// Contract that every SQL static analysis rule must implement.
    /// </summary>
    public interface ISqlReviewRule
    {
        /// <summary>
        /// Gets the unique rule identifier (e.g. "SR001").
        /// </summary>
        string RuleId { get; }

        /// <summary>
        /// Gets a short human-readable description of what this rule checks.
        /// </summary>
        string Description { get; }

        /// <summary>
        /// Gets the category this rule belongs to (e.g. "Performance", "Security", "Reliability").
        /// </summary>
        string Category { get; }

        /// <summary>
        /// Gets the default severity of issues raised by this rule.
        /// </summary>
        Severity Severity { get; }

        /// <summary>
        /// Gets or sets whether this rule is active.
        /// </summary>
        bool IsEnabled { get; set; }

        /// <summary>
        /// Gets or sets the quick-fix suggestion string.
        /// </summary>
        string SuggestedFix { get; set; }

        /// <summary>
        /// Analyzes the provided T-SQL AST and returns all issues detected.
        /// </summary>
        /// <param name="fragment">The parsed T-SQL AST fragment.</param>
        /// <param name="sourceText">The full raw T-SQL source text.</param>
        /// <param name="objectName">Fully qualified name of the database object (e.g. dbo.GetOrders).</param>
        /// <param name="dbModel">The optional database schema metadata model.</param>
        /// <returns>A list of detected issues.</returns>
        List<CodeIssue> Analyze(TSqlFragment fragment, string sourceText, string objectName, DatabaseModel dbModel = null);
    }
}
