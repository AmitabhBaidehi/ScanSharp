using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ScanSharp.Core.Rules
{
    /// <summary>
    /// Orchestrates execution of all enabled rules against a single FileContext.
    /// Catches and logs per-rule exceptions so that a failing rule never stops
    /// the overall scan — it merely skips that rule for the current file.
    /// </summary>
    public class RuleEngine
    {
        private readonly List<ICodeReviewRule> _rules;

        /// <summary>
        /// Initialises the engine with the complete list of rules (enabled and disabled).
        /// </summary>
        /// <param name="rules">Full rule list produced by RuleLoader.</param>
        public RuleEngine(List<ICodeReviewRule> rules)
        {
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        /// <summary>
        /// Executes all enabled, applicable rules against the provided file context
        /// and returns the aggregate list of detected issues.
        /// </summary>
        /// <param name="context">The populated file context for a single file.</param>
        /// <returns>All issues detected across every applicable rule.</returns>
        public List<CodeIssue> Execute(FileContext context)
        {
            if (context is null)
                throw new ArgumentNullException(nameof(context));

            var issues = new List<CodeIssue>();

            foreach (var rule in _rules.Where(r => r.IsEnabled && r.AppliesTo(context.FileType)))
            {
                try
                {
                    var ruleIssues = rule.Analyze(context);
                    if (ruleIssues != null)
                        issues.AddRange(ruleIssues);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(
                        $"[RuleEngine] Rule {rule.RuleId} threw on {context.FileName}: {ex.Message}");
                }
            }

            return issues;
        }

        /// <summary>
        /// Gets a read-only view of all rules registered with this engine.
        /// </summary>
        public IReadOnlyList<ICodeReviewRule> Rules => _rules.AsReadOnly();
    }
}
