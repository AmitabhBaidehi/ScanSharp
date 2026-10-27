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
    /// SPM030 — Unmanaged SPSite/SPWeb Disposal and Memory Leak Prevention.
    /// Detection: [ROSLYN-AST / CONTEXT-AWARE] — Validates that SPSite and SPWeb instances created
    /// via 'new SPSite(...)' or '.OpenWeb(...)' are properly disposed via using statements,
    /// try/finally blocks, or explicit .Dispose() calls. Excludes SPContext.Current references.
    /// </summary>
    public class SPM030DisposalRule : CodeReviewRuleBase
    {
        private static readonly string[] DisposableTypes = { "SPSite", "SPWeb" };

        private static readonly Regex RegexFallbackCreation = new Regex(
            @"(?i)(?:SPSite|SPWeb|var)\s+(\w+)\s*=\s*(?:new\s+SPSite\b|[\w.]+\.OpenWeb\s*\()",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <inheritdoc/>
        public override string RuleId => "SPM030";

        /// <inheritdoc/>
        public override string Title => "Unmanaged SPSite/SPWeb Memory Leak";

        /// <inheritdoc/>
        public override string Description => "Unmanaged SPSite/SPWeb Memory Leak Risk.";

        /// <inheritdoc/>
        public override string Category => "Full-Trust";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Wrap SPSite and SPWeb objects in 'using' statements or ensure they are disposed deterministically in a try/finally block to prevent native SharePoint memory leaks in SharePoint SE.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType)
        {
            return fileType == FileTypeTokens.CSharp || fileType == FileTypeTokens.Aspx;
        }

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            if (context.SyntaxTree != null)
            {
                AnalyzeWithRoslyn(context, issues);
            }
            else
            {
                AnalyzeWithContextFallback(context, issues);
            }

            return issues;
        }

        private void AnalyzeWithRoslyn(FileContext context, List<CodeIssue> issues)
        {
            var root = context.SyntaxTree.GetRoot();

            // 0. Check FieldDeclarationSyntax: private SPSite _cachedSite;
            var fieldDeclarations = root.DescendantNodes().OfType<FieldDeclarationSyntax>();
            foreach (var field in fieldDeclarations)
            {
                string fieldType = field.Declaration?.Type?.ToString() ?? string.Empty;
                if (DisposableTypes.Any(t => fieldType.Equals(t, StringComparison.OrdinalIgnoreCase)))
                {
                    int lineNumField = field.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    var fieldIssue = CreateIssue(context, lineNumField,
                        methodName: string.Empty,
                        description: $"SharePoint '{fieldType}' declared as class field/property; verify containing class implements IDisposable.",
                        recommendation: "Implement IDisposable in the containing class and dispose the field in Dispose(bool disposing).",
                        severity: Severity.Medium);

                    fieldIssue.Title = Title;
                    fieldIssue.Confidence = "Review";
                    fieldIssue.DetectionType = "Roslyn-AST";
                    fieldIssue.FindingSubtype = "FieldLifetimeReview";
                    fieldIssue.MigrationImpact = "Advisory. Class-level lifecycle management required.";
                    issues.Add(fieldIssue);
                }
            }

            // 1. Check ObjectCreationExpressionSyntax: new SPSite(...)
            var objectCreations = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();
            foreach (var creation in objectCreations)
            {
                string typeName = creation.Type?.ToString() ?? string.Empty;
                if (!DisposableTypes.Any(t => typeName.Equals(t, StringComparison.OrdinalIgnoreCase)))
                    continue;

                // Check if creation is inside a using statement
                if (IsEnclosedInUsing(creation))
                    continue;

                var containingMethod = creation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                string varName = GetAssignedVariableName(creation);

                // Factory pattern: direct return or returned variable
                if (containingMethod != null && (creation.Parent is ReturnStatementSyntax || (!string.IsNullOrEmpty(varName) && IsVariableReturned(containingMethod, varName, creation))))
                {
                    int lineNumRet = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    var reviewIssue = CreateIssue(context, lineNumRet,
                        methodName: containingMethod.Identifier.Text,
                        description: $"SharePoint '{typeName}' returned to caller (factory pattern); verify calling code disposes the returned instance.",
                        recommendation: "Ensure callers wrap invocations in using blocks or explicit Dispose calls.",
                        severity: Severity.Low);

                    reviewIssue.Title = Title;
                    reviewIssue.Confidence = "Review";
                    reviewIssue.DetectionType = "Roslyn-AST";
                    reviewIssue.FindingSubtype = "FactoryReturnReview";
                    reviewIssue.MigrationImpact = "Advisory. Ownership transfer to caller.";
                    issues.Add(reviewIssue);
                    continue;
                }

                // Check if variable assigned is disposed later in the method
                if (containingMethod != null && !string.IsNullOrEmpty(varName) && IsVariableDisposedInMethod(containingMethod, varName))
                {
                    continue;
                }

                // Check if stored in a class field or property
                if (IsStoredInField(creation))
                {
                    int lineNumField = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    var fieldIssue = CreateIssue(context, lineNumField,
                        methodName: containingMethod?.Identifier.Text ?? string.Empty,
                        description: $"SharePoint '{typeName}' stored in class field/property; verify containing class implements IDisposable.",
                        recommendation: "Implement IDisposable in the containing class and dispose the field in Dispose(bool disposing).",
                        severity: Severity.Medium);

                    fieldIssue.Title = Title;
                    fieldIssue.Confidence = "Review";
                    fieldIssue.DetectionType = "Roslyn-AST";
                    fieldIssue.FindingSubtype = "FieldLifetimeReview";
                    fieldIssue.MigrationImpact = "Advisory. Class-level lifecycle management required.";
                    issues.Add(fieldIssue);
                    continue;
                }

                int lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                var issue = CreateIssue(context, lineNum,
                    methodName: containingMethod?.Identifier.Text ?? string.Empty,
                    description: $"SharePoint '{typeName}' instantiated without guaranteed 'using' block or Dispose() call.",
                    recommendation: Recommendation,
                    severity: Severity.Critical);

                issue.Title = Title;
                issue.Confidence = "High";
                issue.DetectionType = "Roslyn-AST";
                issue.FindingSubtype = typeName.Equals("SPSite", StringComparison.OrdinalIgnoreCase) ? "SPSiteUndisposed" : "SPWebUndisposed";
                issue.MigrationImpact = "Critical memory leak hazard. Undisposed SPSite/SPWeb COM wrappers accumulate in w3wp.exe process memory, causing worker process recycling and out-of-memory errors.";
                issue.SuggestedFix = "using (SPSite site = new SPSite(url))\n{\n    using (SPWeb web = site.OpenWeb())\n    {\n        // Work with SharePoint objects safely\n    }\n}";

                issues.Add(issue);
            }

            // 2. Check InvocationExpressionSyntax: site.OpenWeb(...)
            var invocations = root.DescendantNodes().OfType<InvocationExpressionSyntax>();
            foreach (var invocation in invocations)
            {
                string expr = invocation.Expression?.ToString() ?? string.Empty;
                if (!expr.EndsWith(".OpenWeb", StringComparison.OrdinalIgnoreCase) &&
                    !expr.Equals("OpenWeb", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Exclude SPContext.Current references
                if (expr.IndexOf("SPContext", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                if (IsEnclosedInUsing(invocation))
                    continue;

                var containingMethod = invocation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                string varName = GetAssignedVariableName(invocation);

                if (containingMethod != null && (invocation.Parent is ReturnStatementSyntax || (!string.IsNullOrEmpty(varName) && IsVariableReturned(containingMethod, varName, invocation))))
                {
                    int lineNumRet = invocation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    var reviewIssue = CreateIssue(context, lineNumRet,
                        methodName: containingMethod.Identifier.Text,
                        description: "SPWeb returned to caller (factory pattern); verify calling code disposes the returned instance.",
                        recommendation: "Ensure callers wrap invocations in using blocks or explicit Dispose calls.",
                        severity: Severity.Low);

                    reviewIssue.Title = Title;
                    reviewIssue.Confidence = "Review";
                    reviewIssue.DetectionType = "Roslyn-AST";
                    reviewIssue.FindingSubtype = "FactoryReturnReview";
                    reviewIssue.MigrationImpact = "Advisory. Ownership transfer to caller.";
                    issues.Add(reviewIssue);
                    continue;
                }

                if (containingMethod != null && !string.IsNullOrEmpty(varName) && IsVariableDisposedInMethod(containingMethod, varName))
                {
                    continue;
                }

                if (IsStoredInField(invocation))
                {
                    int lineNumField = invocation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    var fieldIssue = CreateIssue(context, lineNumField,
                        methodName: containingMethod?.Identifier.Text ?? string.Empty,
                        description: "SPWeb stored in class field/property; verify containing class implements IDisposable.",
                        recommendation: "Implement IDisposable in the containing class and dispose the field in Dispose(bool disposing).",
                        severity: Severity.Medium);

                    fieldIssue.Title = Title;
                    fieldIssue.Confidence = "Review";
                    fieldIssue.DetectionType = "Roslyn-AST";
                    fieldIssue.FindingSubtype = "FieldLifetimeReview";
                    fieldIssue.MigrationImpact = "Advisory. Class-level lifecycle management required.";
                    issues.Add(fieldIssue);
                    continue;
                }

                int lineNum = invocation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                var issue = CreateIssue(context, lineNum,
                    methodName: containingMethod?.Identifier.Text ?? string.Empty,
                    description: "SPWeb instance opened via .OpenWeb() without guaranteed 'using' block or Dispose() call.",
                    recommendation: Recommendation,
                    severity: Severity.Critical);

                issue.Title = Title;
                issue.Confidence = "High";
                issue.DetectionType = "Roslyn-AST";
                issue.FindingSubtype = "SPWebUndisposed";
                issue.MigrationImpact = "Critical memory leak hazard. Undisposed SPWeb instances hold unmanaged C++ COM references to SharePoint database objects.";
                issue.SuggestedFix = "using (SPWeb web = site.OpenWeb())\n{\n    // Operations on SPWeb\n}";

                issues.Add(issue);
            }
        }

        private static bool IsEnclosedInUsing(SyntaxNode node)
        {
            // 1. Direct ancestor is UsingStatementSyntax
            if (node.Ancestors().OfType<UsingStatementSyntax>().Any())
                return true;

            // 2. Check local declaration statement with using keyword (C# 8+ using var)
            var localDecl = node.Ancestors().OfType<LocalDeclarationStatementSyntax>().FirstOrDefault();
            if (localDecl != null && localDecl.UsingKeyword.Kind() == SyntaxKind.UsingKeyword)
            {
                return true;
            }

            return false;
        }

        private static bool IsStoredInField(SyntaxNode node)
        {
            var assignExpr = node.Ancestors().OfType<AssignmentExpressionSyntax>().FirstOrDefault();
            if (assignExpr != null)
            {
                if (assignExpr.Left is MemberAccessExpressionSyntax memberAccess)
                {
                    return true;
                }
                if (assignExpr.Left is IdentifierNameSyntax id)
                {
                    string name = id.Identifier.Text;
                    if (name.StartsWith("_") || name.StartsWith("m_"))
                        return true;
                }
            }
            return false;
        }

        private static bool IsVariableReturned(MethodDeclarationSyntax method, string variableName, SyntaxNode creationOrInvocation)
        {
            if (method == null) return false;

            // Direct return statement: return new SPSite(...);
            if (creationOrInvocation.Parent is ReturnStatementSyntax)
                return true;

            // Return variableName;
            var returnStatements = method.DescendantNodes().OfType<ReturnStatementSyntax>();
            foreach (var ret in returnStatements)
            {
                if (ret.Expression is IdentifierNameSyntax id && id.Identifier.Text.Equals(variableName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetAssignedVariableName(SyntaxNode node)
        {
            // Case: SPSite site = new SPSite(...);
            var varDeclarator = node.Ancestors().OfType<VariableDeclaratorSyntax>().FirstOrDefault();
            if (varDeclarator != null)
            {
                return varDeclarator.Identifier.Text;
            }

            // Case: site = new SPSite(...);
            var assignExpr = node.Ancestors().OfType<AssignmentExpressionSyntax>().FirstOrDefault();
            if (assignExpr != null && assignExpr.Left is IdentifierNameSyntax id)
            {
                return id.Identifier.Text;
            }

            return null;
        }

        private static bool IsVariableDisposedInMethod(MethodDeclarationSyntax method, string variableName)
        {
            if (method == null || string.IsNullOrEmpty(variableName)) return false;

            var methodInvocations = method.DescendantNodes().OfType<InvocationExpressionSyntax>();
            foreach (var inv in methodInvocations)
            {
                string invText = inv.Expression?.ToString() ?? string.Empty;
                // Direct Dispose: site.Dispose() or site.Close()
                if (invText.Equals($"{variableName}.Dispose", StringComparison.OrdinalIgnoreCase) ||
                    invText.Equals($"{variableName}.Close", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                // Helper disposal: Dispose(site), Cleanup(site), SafeDispose(site)
                if ((invText.EndsWith("Dispose", StringComparison.OrdinalIgnoreCase) ||
                     invText.EndsWith("Cleanup", StringComparison.OrdinalIgnoreCase) ||
                     invText.EndsWith("Close", StringComparison.OrdinalIgnoreCase)) &&
                    inv.ArgumentList != null &&
                    inv.ArgumentList.Arguments.Any(a => a.ToString().Equals(variableName, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        private void AnalyzeWithContextFallback(FileContext context, List<CodeIssue> issues)
        {
            var matches = RegexFallbackCreation.Matches(context.RawContent);
            foreach (Match match in matches)
            {
                if (CodeContextClassifier.IsComment(context, match.Index))
                    continue;

                int lineNumber = GetLineNumber(context.RawContent, match.Index);
                if (CodeContextClassifier.IsCommentOnlyLine(context, lineNumber))
                    continue;

                string lineText = context.Lines != null && lineNumber <= context.Lines.Length
                    ? context.Lines[lineNumber - 1]
                    : string.Empty;

                // If line contains 'using', assume it is disposed
                if (lineText.IndexOf("using", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                string varName = match.Groups[1].Value;
                // Check if Dispose() is called on this variable later in the file
                if (!string.IsNullOrEmpty(varName) &&
                    Regex.IsMatch(context.RawContent, $@"\b{Regex.Escape(varName)}\.Dispose\s*\("))
                {
                    continue;
                }

                var issue = CreateIssue(context, lineNumber, "",
                    description: "SharePoint SPSite/SPWeb object created without guaranteed using block or Dispose() call.",
                    recommendation: Recommendation,
                    severity: Severity.Critical);

                issue.Title = Title;
                issue.Confidence = "Review";
                issue.DetectionType = "Context-Aware";
                issue.FindingSubtype = "OwnershipUnknown";
                issue.MigrationImpact = "Potential unmanaged memory leak if not disposed.";
                issue.SuggestedFix = "using (SPSite site = new SPSite(url)) { ... }";

                issues.Add(issue);
            }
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
