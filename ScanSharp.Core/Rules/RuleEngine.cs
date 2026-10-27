using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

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
        /// Gets or sets the active rule ID profile filter.
        /// If not null, only rules whose IDs are in this set will be executed.
        /// </summary>
        public HashSet<string> ActiveProfileRuleIds { get; set; }

        /// <summary>
        /// Initialises the engine with the complete list of rules (enabled and disabled).
        /// </summary>
        /// <param name="rules">Full rule list produced by RuleLoader.</param>
        public RuleEngine(List<ICodeReviewRule> rules)
        {
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        /// <summary>
        /// Retrieves a rule by its unique RuleId.
        /// </summary>
        public ICodeReviewRule GetRule(string ruleId)
        {
            if (string.IsNullOrEmpty(ruleId)) return null;
            return _rules.FirstOrDefault(r => string.Equals(r.RuleId, ruleId, StringComparison.OrdinalIgnoreCase));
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

            var validRuleIds = new HashSet<string>(_rules.Select(r => r.RuleId));

            var activeDisabled = new HashSet<string>();
            var nextLineSuppressions = new Dictionary<int, HashSet<string>>();
            var suppressedRulesByLine = new Dictionary<int, HashSet<string>>();

            if (context.Lines != null)
            {
                for (int i = 0; i < context.Lines.Length; i++)
                {
                    int currentLineNum = i + 1;
                    string lineText = context.Lines[i];

                    // Parse line comments for inline suppression directives:
                    // 1. "scansharp-disable-next-line" applies to the single line immediately following this comment.
                    // 2. "scansharp-disable" starts a block-range suppression.
                    // 3. "scansharp-restore" ends a block-range suppression.
                    if (lineText != null && lineText.Contains("scansharp-"))
                    {
                        if (lineText.Contains("scansharp-disable-next-line"))
                        {
                            var rules = ParseRulesFromComment(lineText, "scansharp-disable-next-line", validRuleIds);
                            if (rules.Count > 0)
                            {
                                int nextLineNum = currentLineNum + 1;
                                if (!nextLineSuppressions.TryGetValue(nextLineNum, out var set))
                                {
                                    set = new HashSet<string>();
                                    nextLineSuppressions[nextLineNum] = set;
                                }
                                foreach (var r in rules) set.Add(r);
                            }
                        }
                        else if (lineText.Contains("scansharp-disable"))
                        {
                            var rules = ParseRulesFromComment(lineText, "scansharp-disable", validRuleIds);
                            foreach (var r in rules) activeDisabled.Add(r);
                        }
                        else if (lineText.Contains("scansharp-restore"))
                        {
                            var rules = ParseRulesFromComment(lineText, "scansharp-restore", validRuleIds);
                            foreach (var r in rules) activeDisabled.Remove(r);
                        }
                    }

                    var suppressedForThisLine = new HashSet<string>(activeDisabled);
                    if (nextLineSuppressions.TryGetValue(currentLineNum, out var nextSet))
                    {
                        foreach (var r in nextSet) suppressedForThisLine.Add(r);
                    }

                    if (suppressedForThisLine.Count > 0)
                    {
                        suppressedRulesByLine[currentLineNum] = suppressedForThisLine;
                    }
                }
            }

            var issues = new List<CodeIssue>();

            foreach (var rule in _rules.Where(r => r.IsEnabled))
            {
                if (ActiveProfileRuleIds != null && !ActiveProfileRuleIds.Contains(rule.RuleId))
                {
                    continue;
                }

                var telemetry = GetOrCreateTelemetry(rule);

                if (!rule.AppliesTo(context.FileType))
                {
                    lock (telemetry.UnsupportedFileTypes)
                    {
                        if (!telemetry.UnsupportedFileTypes.Contains(context.FileType))
                        {
                            telemetry.UnsupportedFileTypes.Add(context.FileType);
                        }
                    }
                    continue;
                }

                System.Threading.Interlocked.Increment(ref telemetry._filesExamined);
                telemetry.WasEvaluated = true;

                try
                {
                    var ruleIssues = rule.Analyze(context);
                    if (ruleIssues != null)
                    {
                        int rawMatches = ruleIssues.Count;
                        System.Threading.Interlocked.Add(ref telemetry._matchCount, rawMatches);

                        foreach (var issue in ruleIssues)
                        {
                            bool isSuppressed = context.SuppressedRules != null && context.SuppressedRules.Contains(issue.RuleId);

                            if (!isSuppressed && suppressedRulesByLine.TryGetValue(issue.LineNumber, out var lineSuppressedRules))
                            {
                                if (lineSuppressedRules.Contains(issue.RuleId))
                                {
                                    isSuppressed = true;
                                }
                            }

                            issue.IsSuppressed = isSuppressed;
                            if (!isSuppressed)
                            {
                                System.Threading.Interlocked.Increment(ref telemetry._findingCount);
                            }
                            issues.Add(issue);
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Threading.Interlocked.Increment(ref telemetry._executionErrors);
                    telemetry.ErrorMessage = ex.Message;
                    Debug.WriteLine(
                        $"[RuleEngine] Rule {rule.RuleId} threw on {context.FileName}: {ex.Message}");
                }
            }

            if (context.SyntaxTree != null)
            {
                try
                {
                    var root = context.SyntaxTree.GetRoot();
                    var sourceText = root.GetText();
                    foreach (var issue in issues)
                    {
                        if (string.IsNullOrEmpty(issue.MethodName))
                        {
                            issue.MethodName = FindContainingMethodOrContext(root, sourceText, issue.LineNumber);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[RuleEngine] C# MethodName resolution failed: {ex.Message}");
                }
            }

            return issues;
        }

        private string FindContainingMethodOrContext(SyntaxNode root, Microsoft.CodeAnalysis.Text.SourceText text, int lineNumber)
        {
            try
            {
                int lineIndex = lineNumber - 1;
                if (lineIndex < 0 || lineIndex >= text.Lines.Count)
                    return string.Empty;

                var linePosition = text.Lines[lineIndex].Start;
                var token = root.FindToken(linePosition);
                var node = token.Parent;

                while (node != null)
                {
                    if (node is MethodDeclarationSyntax method)
                    {
                        return method.Identifier.Text;
                    }
                    if (node is ConstructorDeclarationSyntax ctor)
                    {
                        return ctor.Identifier.Text;
                    }
                    if (node is DestructorDeclarationSyntax dtor)
                    {
                        return "~" + dtor.Identifier.Text;
                    }
                    if (node is PropertyDeclarationSyntax prop)
                    {
                        return prop.Identifier.Text;
                    }
                    if (node is EventDeclarationSyntax ev)
                    {
                        return ev.Identifier.Text;
                    }
                    if (node is IndexerDeclarationSyntax indexer)
                    {
                        return "this[]";
                    }
                    node = node.Parent;
                }
            }
            catch
            {
                // Best effort
            }
            return string.Empty;
        }

        /// <summary>
        /// Parses rule IDs following a suppression keyword in an inline comment.
        /// Unknown or invalid rule IDs are ignored (fail-safe design so developers don't accidentally
        /// type incorrect suppression targets and cause compiler-like noise or failure).
        /// </summary>
        private HashSet<string> ParseRulesFromComment(string lineText, string keyword, HashSet<string> validRuleIds)
        {
            var result = new HashSet<string>();
            int idx = lineText.IndexOf(keyword);
            if (idx < 0) return result;

            string suffix = lineText.Substring(idx + keyword.Length);
            var matches = Regex.Matches(suffix, @"[a-zA-Z0-9_-]+");
            foreach (Match match in matches)
            {
                string word = match.Value;
                if (validRuleIds.Contains(word))
                {
                    result.Add(word);
                }
            }
            return result;
        }

        /// <summary>
        /// Gets a read-only view of all rules registered with this engine.
        /// </summary>
        public IReadOnlyList<ICodeReviewRule> Rules => _rules.AsReadOnly();

        /// <summary>
        /// Computes a SHA256 hash representation of the active rule set
        /// (RuleId, IsEnabled, Severity, Patterns, FileTypes, Effort estimates)
        /// to auto-invalidate scan caches when any rule attribute changes.
        /// </summary>
        public string GetRulesHash()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var rule in _rules.OrderBy(r => r.RuleId))
            {
                sb.Append(rule.RuleId).Append(':');
                sb.Append(rule.Title ?? string.Empty).Append(':');
                sb.Append(rule.Description ?? string.Empty).Append(':');
                sb.Append(rule.IsEnabled ? "1" : "0").Append(':');
                sb.Append(rule.Severity.ToString()).Append(':');
                if (rule is GenericRegexRule gr)
                {
                    sb.Append(gr.Pattern ?? string.Empty).Append(':');
                    if (gr.TargetFileTypes != null)
                    {
                        sb.Append(string.Join(",", gr.TargetFileTypes)).Append(':');
                    }
                    sb.Append(gr.BaseEffortHours.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':');
                    sb.Append(gr.EffortPerViolationHours.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':');
                }
            }

                using (var sha256 = System.Security.Cryptography.SHA256.Create())
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
                var hash = sha256.ComputeHash(bytes);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, TelemetryItem> _telemetry =
            new System.Collections.Concurrent.ConcurrentDictionary<string, TelemetryItem>(StringComparer.OrdinalIgnoreCase);

        private class TelemetryItem
        {
            public string RuleId;
            public string Title;
            public string Category;
            public string Severity;
            public string RuntimeClass;
            public bool IsEnabled;
            public bool WasEvaluated;
            public int _filesExamined;
            public int _matchCount;
            public int _findingCount;
            public int _executionErrors;
            public string ErrorMessage = string.Empty;
            public List<string> UnsupportedFileTypes = new List<string>();
        }

        private TelemetryItem GetOrCreateTelemetry(ICodeReviewRule rule)
        {
            return _telemetry.GetOrAdd(rule.RuleId, id =>
            {
                string title = (rule is GenericRegexRule gr && !string.IsNullOrEmpty(gr.Title))
                    ? gr.Title
                    : rule.Description;

                return new TelemetryItem
                {
                    RuleId = rule.RuleId,
                    Title = title,
                    Category = rule.Category,
                    Severity = rule.Severity.ToString(),
                    RuntimeClass = rule.GetType().Name,
                    IsEnabled = rule.IsEnabled
                };
            });
        }

        /// <summary>
        /// Gets a list of RuleExecutionTelemetry objects representing the execution status of every rule.
        /// </summary>
        public List<RuleExecutionTelemetry> GetTelemetry()
        {
            var list = new List<RuleExecutionTelemetry>();
            foreach (var rule in _rules)
            {
                var item = GetOrCreateTelemetry(rule);
                list.Add(new RuleExecutionTelemetry
                {
                    RuleId = item.RuleId,
                    RuleTitle = item.Title,
                    Category = item.Category,
                    Severity = item.Severity,
                    RuntimeClass = item.RuntimeClass,
                    IsEnabled = item.IsEnabled,
                    WasEvaluated = item.WasEvaluated,
                    FilesExamined = item._filesExamined,
                    MatchCount = item._matchCount,
                    FindingCount = item._findingCount,
                    ExecutionErrors = item._executionErrors,
                    ErrorMessage = item.ErrorMessage,
                    UnsupportedFileTypes = new List<string>(item.UnsupportedFileTypes)
                });
            }
            return list.OrderBy(t => t.RuleId).ToList();
        }

        /// <summary>
        /// Resets rule execution telemetry counters for a new scan session.
        /// </summary>
        public void ResetTelemetry()
        {
            _telemetry.Clear();
        }
    }
}
