using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM032 — Unindexed CAML Query (> 5,000 Threshold).
    /// Semantic CAML query analysis:
    /// - Checks for unbounded Where clauses without RowLimit or ViewFields scoping.
    /// - Acknowledges static analysis limitations (actual list size/index metadata requires farm context).
    /// - Emits Confidence: Potential / Review with explicit evidence.
    /// </summary>
    public class SPM032UnindexedCamlRule : CodeReviewRuleBase
    {
        private static readonly Regex UnindexedCamlRegex = new Regex(
            @"(?i)<Query>\s*<Where>.*?</Where>\s*</Query>",
            RegexOptions.Compiled | RegexOptions.Singleline);

        /// <inheritdoc/>
        public override string RuleId => "SPM032";

        /// <inheritdoc/>
        public override string Title => "Unindexed CAML Query (> 5,000 Threshold)";

        /// <inheritdoc/>
        public override string Description =>
            "Unindexed CAML queries against lists exceeding the 5,000 List View Threshold throw SPQueryThrottledException in SharePoint SE.";

        /// <inheritdoc/>
        public override string Category => "Full-Trust";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override string OfficialReference => "Manage large lists and libraries in SharePoint (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/sharepoint/manage-large-lists-and-libraries";

        /// <inheritdoc/>
        public override string PlatformStatus => "Supported";

        /// <inheritdoc/>
        public override string OperationalImpact => "Performance / Reliability";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Add indexed columns to query filters, specify SPQuery.RowLimit <= 5000, scope fields with ViewFields, or use SPListItemCollectionPosition paging.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) =>
            fileType == FileTypeTokens.CSharp || fileType == FileTypeTokens.Xml || fileType == FileTypeTokens.Aspx;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            if (context.SyntaxTree == null && context.FileType == FileTypeTokens.CSharp)
            {
                context.SyntaxTree = CSharpSyntaxTree.ParseText(context.RawContent, new CSharpParseOptions(LanguageVersion.Latest));
            }

            if (context.FileType == FileTypeTokens.CSharp && context.SyntaxTree != null)
            {
                var root = context.SyntaxTree.GetRoot();
                var assignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>();

                foreach (var assignment in assignments)
                {
                    string leftStr = assignment.Left.ToString();
                    if (!leftStr.EndsWith(".Query") && leftStr != "Query") continue;

                    string rightStr = assignment.Right.ToString();
                    if (rightStr.IndexOf("<Where>", StringComparison.OrdinalIgnoreCase) < 0) continue;

                    int line = assignment.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int col = assignment.GetLocation().GetLineSpan().StartLinePosition.Character + 1;
                    var method = assignment.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    string methodName = method?.Identifier.Text ?? string.Empty;
                    string className = assignment.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? string.Empty;

                    // Inspect surrounding block to see if RowLimit or ViewFields is set on the SPQuery instance
                    var block = assignment.Ancestors().OfType<BlockSyntax>().FirstOrDefault();
                    bool hasRowLimit = false;
                    bool hasViewFields = false;

                    if (block != null)
                    {
                        string blockText = block.ToString();
                        hasRowLimit = blockText.IndexOf("RowLimit", StringComparison.OrdinalIgnoreCase) >= 0;
                        hasViewFields = blockText.IndexOf("ViewFields", StringComparison.OrdinalIgnoreCase) >= 0;
                    }

                    string confidence = (!hasRowLimit && !hasViewFields) ? "Potential" : "Review";
                    string subtype = hasRowLimit ? "ScopedCamlQuery" : "UnboundedCamlQuery";

                    var issue = CreateIssue(context, line, methodName,
                        description: "CAML query constructed without verified index filters. If executed against a list exceeding 5,000 items, SharePoint SE will throttle execution with SPQueryThrottledException.",
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.ClassName = className;
                    issue.ColumnNumber = col;
                    issue.Confidence = confidence;
                    issue.DetectionType = "Roslyn-AST";
                    issue.MigrationImpact = "Performance / Reliability";
                    issue.FindingSubtype = subtype;
                    issue.EvidenceNotes = "Potential threshold risk detected. Static analysis cannot verify target list item count or index configuration. Verify the filter field is indexed and confirm list size in the target SharePoint farm.";
                    issue.SuggestedFix = "query.RowLimit = 500; query.ViewFields = \"<FieldRef Name='Title'/>\";";

                    issues.Add(issue);
                }

                return issues;
            }

            // Markup / XML file fallback
            var matches = UnindexedCamlRegex.Matches(context.RawContent);
            foreach (Match m in matches)
            {
                if (CodeContextClassifier.IsComment(context, m.Index))
                    continue;

                int line = GetLineNumber(context.RawContent, m.Index);
                var issue = CreateIssue(context, line, "",
                    description: "CAML <Where> filter defined in markup/XML. Ensure targeted list columns are indexed in SharePoint SE.",
                    recommendation: Recommendation,
                    severity: Severity.High);

                issue.Title = Title;
                issue.Confidence = "Potential";
                issue.DetectionType = "Context-Aware";
                issue.MigrationImpact = "Performance / Reliability";
                issue.FindingSubtype = "MarkupCamlQuery";
                issue.EvidenceNotes = "Potential threshold risk detected. Static analysis cannot verify target list item count or index configuration. Verify the filter field is indexed and confirm list size in the target SharePoint farm.";

                issues.Add(issue);
            }

            return issues;
        }

        private static int GetLineNumber(string content, int index)
        {
            int line = 1;
            for (int i = 0; i < index && i < content.Length; i++)
            {
                if (content[i] == '\n') line++;
            }
            return line;
        }
    }
}
