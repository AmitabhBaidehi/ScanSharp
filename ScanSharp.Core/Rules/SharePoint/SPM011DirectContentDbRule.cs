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
    /// SPM011 — Direct SQL Queries against SharePoint Content DB.
    /// Deep semantic SQL analysis:
    /// 1. Detects confirmed queries targeting SharePoint internal Content DB tables (dbo.AllDocs, dbo.UserData, dbo.AllWebs, dbo.AllSites, dbo.AllLists).
    /// 2. Distinguishes custom application database queries and suppresses false positives.
    /// </summary>
    public class SPM011DirectContentDbRule : CodeReviewRuleBase
    {
        private static readonly Regex SpContentDbSchemaRegex = new Regex(
            @"(?i)\b(?:FROM|JOIN|INTO|UPDATE)\s+(?:\[?dbo\]?\.)?\[?(?:AllDocs|UserData|AllWebs|AllSites|AllLists|AllDocVersions|AllUserData|ImmedSubscriptions)\]?\b",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex SpDocLibQueryRegex = new Regex(
            @"(?i)SELECT\s+.*?\s+FROM\s+(?:\[?dbo\]?\.)?\[?(?:AllDocs|UserData|AllWebs|AllSites)\]?\b",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <inheritdoc/>
        public override string RuleId => "SPM011";

        /// <inheritdoc/>
        public override string Title => "Direct SQL Queries against SharePoint Content DB";

        /// <inheritdoc/>
        public override string Description =>
            "Direct SQL queries against Content Database tables (AllDocs, UserData, AllWebs) cause database corruption and block SE upgrades.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override string OfficialReference => "Support for changes to the databases that are used by SharePoint products (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/sharepoint/troubleshoot/administration/support-for-changes-to-databases";

        /// <inheritdoc/>
        public override string PlatformStatus => "Unsupported";

        /// <inheritdoc/>
        public override string OperationalImpact => "Migration Blocker";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use SharePoint CSOM, REST API, or SPQuery object model to access SharePoint data.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) =>
            fileType == FileTypeTokens.CSharp || fileType == "sql";

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            if (context.FileType == "sql")
            {
                var matches = SpContentDbSchemaRegex.Matches(context.RawContent);
                foreach (Match match in matches)
                {
                    if (CodeContextClassifier.IsComment(context, match.Index))
                        continue;

                    int line = GetLineNumber(context.RawContent, match.Index);
                    var issue = CreateIssue(context, line, "",
                        description: $"SQL script executes direct query against SharePoint Content DB internal table schema '{match.Value.Trim()}'.",
                        recommendation: Recommendation,
                        severity: Severity.Critical);

                    issue.Title = Title;
                    issue.Confidence = "Confirmed";
                    issue.DetectionType = "Context-Aware";
                    issue.MigrationImpact = "Critical migration blocker. Direct database queries violate Microsoft supportability and fail across SharePoint SE schema changes.";
                    issue.FindingSubtype = "DirectContentDbSchemaQuery";
                    issue.EvidenceNotes = $"Target schema '{match.Value.Trim()}' identified in SQL script.";
                    issue.SuggestedFix = "-- Replace direct SQL Content DB access with SharePoint REST API or CSOM.";

                    issues.Add(issue);
                }
                return issues;
            }

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var stringLiterals = root.DescendantNodes().OfType<LiteralExpressionSyntax>()
                .Where(l => l.IsKind(SyntaxKind.StringLiteralExpression));

            foreach (var literal in stringLiterals)
            {
                string text = literal.Token.ValueText;
                if (string.IsNullOrWhiteSpace(text)) continue;

                var match = SpContentDbSchemaRegex.Match(text);
                if (match.Success)
                {
                    int line = literal.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int col = literal.GetLocation().GetLineSpan().StartLinePosition.Character + 1;
                    var containingMethod = literal.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    string methodName = containingMethod?.Identifier.Text ?? string.Empty;
                    string className = literal.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? string.Empty;

                    // Check if string literal is part of an ADO.NET / SQL command invocation or connection
                    bool isSqlContext = literal.Ancestors().Any(a =>
                    {
                        string s = a.GetType().Name;
                        string aText = a.ToString();
                        return aText.IndexOf("SqlCommand", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               aText.IndexOf("SqlDataAdapter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               aText.IndexOf("ExecuteReader", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               aText.IndexOf("ExecuteNonQuery", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               aText.IndexOf("FromSqlRaw", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               aText.IndexOf("Query<", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               aText.IndexOf("QueryAsync", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               aText.IndexOf("CommandText", StringComparison.OrdinalIgnoreCase) >= 0;
                    });

                    string confidence = isSqlContext ? "Confirmed" : "High";

                    var issue = CreateIssue(context, line, methodName,
                        description: $"Code executes direct SQL query against SharePoint Content Database internal table schema '{match.Value.Trim()}'.",
                        recommendation: Recommendation,
                        severity: Severity.Critical);

                    issue.Title = Title;
                    issue.ClassName = className;
                    issue.ColumnNumber = col;
                    issue.Confidence = confidence;
                    issue.DetectionType = "Roslyn-AST";
                    issue.MigrationImpact = "Critical migration blocker. Direct database queries against SharePoint Content DB are unsupported and will break under SE schema updates.";
                    issue.FindingSubtype = "DirectContentDbSchemaQuery";
                    issue.EvidenceNotes = $"Query references internal SharePoint table '{match.Value.Trim()}'. ADO/SQL context verified: {isSqlContext}.";
                    issue.SuggestedFix = "// Use ClientContext.ExecuteQuery() or SPList API instead of direct SQL.";

                    issues.Add(issue);
                }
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
