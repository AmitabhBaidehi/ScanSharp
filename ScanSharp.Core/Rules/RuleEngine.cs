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

            foreach (var rule in _rules.Where(r => r.IsEnabled && r.AppliesTo(context.FileType)))
            {
                if (ActiveProfileRuleIds != null && !ActiveProfileRuleIds.Contains(rule.RuleId))
                {
                    continue;
                }
                try
                {
                    var ruleIssues = rule.Analyze(context);
                    if (ruleIssues != null)
                    {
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
                            issues.Add(issue);
                        }
                    }
                }
                catch (Exception ex)
                {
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
    }
}
