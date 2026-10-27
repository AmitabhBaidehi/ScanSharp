using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM025 — Synchronous CSOM ExecuteQuery() on UI Thread.
    /// Deep Roslyn AST analysis:
    /// - Detects synchronous ClientContext.ExecuteQuery() calls.
    /// - Analyzes containing method context (ASP.NET page lifecycle, event handler, async method).
    /// - Flags UI/request thread blocking vs background jobs.
    /// </summary>
    public class SPM025SyncCsomExecuteQueryRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SPM025";

        /// <inheritdoc/>
        public override string Title => "Synchronous CSOM ExecuteQuery() on UI Thread";

        /// <inheritdoc/>
        public override string Description =>
            "Synchronous ExecuteQuery() blocks the HTTP request execution thread, leading to thread pool starvation, latency spikes, and gateway timeouts.";

        /// <inheritdoc/>
        public override string Category => "Client-Side";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override string OfficialReference => "Complete basic operations using SharePoint client object model code (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/sharepoint/dev/sp-add-ins/complete-basic-operations-using-sharepoint-client-library-code";

        /// <inheritdoc/>
        public override string PlatformStatus => "Supported but discouraged";

        /// <inheritdoc/>
        public override string OperationalImpact => "Performance / Reliability";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use ExecuteQueryAsync() or Task-based asynchronous CSOM execution with retry backoff handling.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent)) return issues;

            if (context.SyntaxTree == null && context.FileType == FileTypeTokens.CSharp)
            {
                context.SyntaxTree = CSharpSyntaxTree.ParseText(context.RawContent, new CSharpParseOptions(LanguageVersion.Latest));
            }

            if (context.SyntaxTree != null)
            {
                var root = context.SyntaxTree.GetRoot();
                var invocations = root.DescendantNodes().OfType<InvocationExpressionSyntax>().ToList();

                foreach (var inv in invocations)
                {
                    if (!IsSyncExecuteQuery(inv))
                        continue;

                    int line = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int col = inv.GetLocation().GetLineSpan().StartLinePosition.Character + 1;
                    var method = inv.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    string methodName = method?.Identifier.Text ?? string.Empty;
                    var classDecl = inv.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault();
                    string className = classDecl?.Identifier.Text ?? string.Empty;
                    string baseTypes = classDecl?.BaseList?.ToString() ?? string.Empty;

                    bool isAsyncMethod = method != null && method.Modifiers.Any(m => m.IsKind(SyntaxKind.AsyncKeyword));
                    bool isInsideTaskRun = inv.Ancestors().OfType<InvocationExpressionSyntax>()
                        .Any(parent => parent.Expression.ToString().IndexOf("Task.Run", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       parent.Expression.ToString().IndexOf("ThreadPool.QueueUserWorkItem", StringComparison.OrdinalIgnoreCase) >= 0);
                    bool isJob = baseTypes.IndexOf("SPJobDefinition", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 className.IndexOf("Job", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isWebContext = baseTypes.IndexOf("Page", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        baseTypes.IndexOf("UserControl", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        baseTypes.IndexOf("WebPart", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        baseTypes.IndexOf("IHttpHandler", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        methodName.StartsWith("Page_", StringComparison.OrdinalIgnoreCase) ||
                                        methodName.EndsWith("_Click", StringComparison.OrdinalIgnoreCase);

                    string subtype;
                    string confidence;
                    string evidenceNotes;

                    if (isWebContext)
                    {
                        subtype = "HttpRequestContext";
                        confidence = "High";
                        evidenceNotes = $"Synchronous ExecuteQuery invoked in ASP.NET request/page lifecycle ({className}.{methodName}). Synchronous network round-trips hold IIS worker threads and increase HTTP gateway timeout risks.";
                    }
                    else if (isInsideTaskRun || isJob)
                    {
                        subtype = "BackgroundExecution";
                        confidence = "Potential";
                        evidenceNotes = $"Synchronous ExecuteQuery invoked in background task or job context ({className}.{methodName}). While off the request thread, synchronous CSOM blocks worker threads and should be migrated to ExecuteQueryAsync.";
                    }
                    else if (isAsyncMethod)
                    {
                        subtype = "AsyncMethodSyncCall";
                        confidence = "High";
                        evidenceNotes = $"Synchronous ExecuteQuery invoked inside async method '{methodName}'. Replace with 'await clientContext.ExecuteQueryAsync()'.";
                    }
                    else
                    {
                        subtype = "SynchronousServerMethod";
                        confidence = "Potential";
                        evidenceNotes = $"Synchronous ExecuteQuery invoked in server method '{methodName}'. Synchronous CSOM execution introduces blocking network I/O latency.";
                    }

                    var issue = CreateIssue(context, line, methodName,
                        description: "Synchronous ClientContext.ExecuteQuery() invocation detected. Synchronous CSOM calls block the executing thread during network I/O.",
                        recommendation: Recommendation,
                        severity: Severity.Medium);

                    issue.Title = Title;
                    issue.ClassName = className;
                    issue.ColumnNumber = col;
                    issue.Confidence = confidence;
                    issue.DetectionType = "Roslyn-AST";
                    issue.MigrationImpact = "Performance / Reliability";
                    issue.FindingSubtype = subtype;
                    issue.EvidenceNotes = evidenceNotes;
                    issue.SuggestedFix = "await clientContext.ExecuteQueryAsync();";

                    issues.Add(issue);
                }

                // Snippet fallback (no class declaration)
                if (issues.Count == 0 && !root.DescendantNodes().OfType<ClassDeclarationSyntax>().Any() &&
                    context.RawContent.IndexOf("ExecuteQuery()", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    context.RawContent.IndexOf("ExecuteQueryAsync()", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    var issue = CreateIssue(context, 1, "",
                        description: "Synchronous ExecuteQuery() call detected in snippet.",
                        recommendation: Recommendation,
                        severity: Severity.Medium);

                    issue.Title = Title;
                    issue.Confidence = "Potential";
                    issue.DetectionType = "Context-Aware";
                    issue.FindingSubtype = "SyncExecuteQuerySnippet";
                    issue.EvidenceNotes = "ExecuteQuery() pattern identified.";

                    issues.Add(issue);
                }
            }

            return issues;
        }

        private static bool IsSyncExecuteQuery(InvocationExpressionSyntax inv)
        {
            if (inv.Expression is MemberAccessExpressionSyntax ma)
            {
                return ma.Name.Identifier.Text == "ExecuteQuery";
            }
            return false;
        }
    }
}
