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
    /// SPM010 — SPSecurity.RunWithElevatedPrivileges Elevation of Privilege Pattern.
    /// Deep Roslyn AST analysis inspecting elevated delegate bodies:
    /// 1. Detects ambient context leaks (SPContext.Current.Web/Site inside delegate - Critical/Confirmed).
    /// 2. Detects direct user input propagation into elevated actions (Critical/Confirmed).
    /// 3. Detects proper SPSite instantiation inside delegate (High/Review).
    /// </summary>
    public class SPM010ElevationOfPrivilegeRule : CodeReviewRuleBase
    {
        private const string ElevatedMethodName = "RunWithElevatedPrivileges";

        /// <inheritdoc/>
        public override string RuleId => "SPM010";

        /// <inheritdoc/>
        public override string Title => "SPSecurity.RunWithElevatedPrivileges Elevation of Privilege Pattern";

        /// <inheritdoc/>
        public override string Description =>
            "Usage of SPSecurity.RunWithElevatedPrivileges executes code under the SHAREPOINT\\system account, which bypasses SharePoint security permissions and requires migration review.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override string OfficialReference => "Elevated Privileges in SharePoint Object Model (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/previous-versions/office/developer/sharepoint-2010/ee538255(v=office.14)";

        /// <inheritdoc/>
        public override string PlatformStatus => "Supported but discouraged";

        /// <inheritdoc/>
        public override string OperationalImpact => "Security Risk";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Review elevation context to ensure user authorization is verified; refactor to scoped App-Only CSOM or modern SharePoint delegated tokens.";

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

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var invocations = root.DescendantNodes().OfType<InvocationExpressionSyntax>().ToList();

            foreach (var inv in invocations)
            {
                if (!IsRunWithElevatedPrivileges(inv))
                    continue;

                int lineNumber = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                int columnNumber = inv.GetLocation().GetLineSpan().StartLinePosition.Character + 1;
                var containingMethod = inv.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                string methodName = containingMethod?.Identifier.Text ?? string.Empty;
                string className = inv.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? string.Empty;

                // Inspect the delegate argument (lambda or anonymous method or method group)
                var delegateArg = inv.ArgumentList.Arguments.FirstOrDefault()?.Expression;

                bool usesAmbientContext = false;
                bool createsNewSpSite = false;
                bool usesUntrustedInput = false;

                if (delegateArg != null)
                {
                    var descendantNodes = delegateArg.DescendantNodes().ToList();

                    // Check for ambient context leak: SPContext.Current.Web / SPContext.Current.Site
                    usesAmbientContext = descendantNodes.Any(n =>
                    {
                        string s = n.ToString();
                        return s.IndexOf("SPContext.Current", StringComparison.OrdinalIgnoreCase) >= 0;
                    });

                    // Check for new SPSite / OpenWeb creation inside delegate
                    createsNewSpSite = descendantNodes.Any(n =>
                    {
                        if (n is ObjectCreationExpressionSyntax oce)
                        {
                            string typeStr = oce.Type.ToString();
                            return typeStr == "SPSite" || typeStr.EndsWith(".SPSite");
                        }
                        if (n is InvocationExpressionSyntax ies)
                        {
                            string expr = ies.Expression.ToString();
                            return expr.EndsWith(".OpenWeb") || expr.EndsWith(".OpenWeb()");
                        }
                        return false;
                    });

                    // Check for direct request parameter consumption inside delegate
                    usesUntrustedInput = descendantNodes.Any(n =>
                    {
                        string s = n.ToString();
                        return s.IndexOf("Request.QueryString", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               s.IndexOf("Request.Form", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               s.IndexOf("Request.Params", StringComparison.OrdinalIgnoreCase) >= 0;
                    });
                }

                string confidence;
                string findingSubtype;
                string evidenceNotes;
                string description;
                Severity issueSeverity = Severity.Critical;

                if (usesAmbientContext)
                {
                    confidence = "Confirmed";
                    findingSubtype = "AmbientContextLeak";
                    description = "RunWithElevatedPrivileges references ambient 'SPContext.Current' inside delegate. Ambient SPContext retains original user permissions rather than elevating privileges, leading to inconsistent security contexts.";
                    evidenceNotes = "Delegate body directly accesses SPContext.Current without creating a new elevated SPSite object.";
                }
                else if (usesUntrustedInput)
                {
                    confidence = "Confirmed";
                    findingSubtype = "UntrustedInputInElevation";
                    description = "RunWithElevatedPrivileges directly processes raw HTTP Request parameters inside elevated context without explicit permission checks, creating privilege escalation vulnerability.";
                    evidenceNotes = "HttpRequest parameters (QueryString/Form) are read and evaluated inside elevated delegate.";
                }
                else if (createsNewSpSite)
                {
                    confidence = "Review";
                    findingSubtype = "ElevationReview";
                    description = "RunWithElevatedPrivileges instantiates a new SPSite inside delegate. Pattern is structurally valid, but requires migration security audit to confirm elevated access is intentional and necessary in SharePoint SE.";
                    evidenceNotes = "New SPSite instance constructed within delegate; review authorization requirements.";
                }
                else
                {
                    confidence = "Potential";
                    findingSubtype = "AmbiguousElevation";
                    description = "RunWithElevatedPrivileges invoked. Verify that target SharePoint objects are properly scoped and authorization is validated before execution.";
                    evidenceNotes = "RunWithElevatedPrivileges delegate detected; verify delegate implementation.";
                }

                var issue = CreateIssue(context, lineNumber, methodName,
                    description: description,
                    recommendation: Recommendation,
                    severity: issueSeverity);

                issue.Title = Title;
                issue.ClassName = className;
                issue.ColumnNumber = columnNumber;
                issue.Confidence = confidence;
                issue.DetectionType = "Roslyn-AST";
                issue.MigrationImpact = "Security Risk";
                issue.FindingSubtype = findingSubtype;
                issue.EvidenceNotes = evidenceNotes;
                issue.SuggestedFix = "// Avoid RunWithElevatedPrivileges; use proper user impersonation or App-Only tokens.";

                issues.Add(issue);
            }

            return issues;
        }

        private static bool IsRunWithElevatedPrivileges(InvocationExpressionSyntax inv)
        {
            if (inv.Expression is MemberAccessExpressionSyntax ma)
            {
                return ma.Name.Identifier.Text == ElevatedMethodName &&
                       (ma.Expression.ToString().EndsWith("SPSecurity") || ma.Expression.ToString() == "SPSecurity");
            }

            string text = inv.Expression.ToString();
            return text.EndsWith("SPSecurity.RunWithElevatedPrivileges") || text == "RunWithElevatedPrivileges";
        }
    }
}
