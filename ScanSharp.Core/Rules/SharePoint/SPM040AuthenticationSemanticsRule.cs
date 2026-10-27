using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM040 — Classic NTLM Web Application Authentication.
    /// Configuration-aware authentication analysis:
    /// - Distinguishes legacy classic-mode Windows authentication from Claims-based Windows (NTLM/Kerberos), FBA, SAML, and OIDC.
    /// - Does NOT flag supported Claims + NTLM as a migration blocker.
    /// </summary>
    public class SPM040AuthenticationSemanticsRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SPM040";

        /// <inheritdoc/>
        public override string Title => "Classic NTLM Web Application Authentication";

        /// <inheritdoc/>
        public override string Description =>
            "Classic-mode Windows authentication without Claims is deprecated and unsupported in SharePoint Subscription Edition.";

        /// <inheritdoc/>
        public override string Category => "Authentication";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override string OfficialReference => "Authentication in SharePoint Server Subscription Edition (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/sharepoint/security-for-sharepoint-server/plan-user-authentication";

        /// <inheritdoc/>
        public override string PlatformStatus => "Deprecated";

        /// <inheritdoc/>
        public override string OperationalImpact => "Security Risk";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Migrate Web Applications to Claims-based authentication using OIDC 1.0, SAML 1.1/2.0, or Windows Claims with Kerberos.";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) =>
            fileType == FileTypeTokens.Config || fileType == FileTypeTokens.Xml;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            if (context.RawContent.IndexOf("<authentication", StringComparison.OrdinalIgnoreCase) < 0)
                return issues;

            try
            {
                var doc = XDocument.Parse(context.RawContent, LoadOptions.SetLineInfo);
                var authElements = doc.Descendants("authentication");

                foreach (var el in authElements)
                {
                    string mode = el.Attribute("mode")?.Value ?? string.Empty;
                    if (!mode.Equals("Windows", StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Check if Claims / SPIdentity / STS module is configured in the web.config
                    bool hasClaimsConfig = doc.ToString().IndexOf("Microsoft.SharePoint.IdentityModel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          doc.ToString().IndexOf("ClaimsAuthenticationManager", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          doc.ToString().IndexOf("SPClaims", StringComparison.OrdinalIgnoreCase) >= 0;

                    var lineInfo = (System.Xml.IXmlLineInfo)el;
                    int lineNumber = lineInfo?.HasLineInfo() == true ? lineInfo.LineNumber : 1;
                    int colNumber = lineInfo?.HasLineInfo() == true ? lineInfo.LinePosition : 1;

                    string confidence;
                    string subtype;
                    string desc;

                    if (!hasClaimsConfig)
                    {
                        confidence = "High";
                        subtype = "ClassicModeWindowsAuth";
                        desc = "Classic-mode Windows authentication configured without Claims identity pipeline. SharePoint SE requires Claims-based authentication for all Web Applications.";
                    }
                    else
                    {
                        confidence = "Review";
                        subtype = "WindowsClaimsAuth";
                        desc = "Windows authentication configured with Claims pipeline. While Windows Claims (NTLM/Kerberos) is supported in SharePoint SE, modern OIDC or SAML is recommended for enhanced security.";
                    }

                    var issue = CreateIssue(context, lineNumber, "",
                        description: desc,
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.ColumnNumber = colNumber;
                    issue.Confidence = confidence;
                    issue.DetectionType = "Context-Aware";
                    issue.MigrationImpact = "Architecture review. Ensure target SharePoint SE Web Application is provisioned in Claims mode.";
                    issue.FindingSubtype = subtype;
                    issue.EvidenceNotes = $"authentication mode='Windows', hasClaimsConfig={hasClaimsConfig}.";
                    issue.SuggestedFix = "<system.identityModel><identityConfiguration>...</identityConfiguration></system.identityModel>";

                    issues.Add(issue);
                }
            }
            catch
            {
                // Fallback XML check
                if (context.RawContent.IndexOf("<authentication mode=\"Windows\"", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    int line = GetLineNumber(context.RawContent, context.RawContent.IndexOf("<authentication mode=\"Windows\"", StringComparison.OrdinalIgnoreCase));
                    var issue = CreateIssue(context, line, "",
                        description: "Windows authentication mode configured in web.config. Verify Claims-based Web Application mapping in SharePoint SE.",
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.Confidence = "Potential";
                    issue.DetectionType = "Context-Aware";
                    issue.FindingSubtype = "AuthModeReview";
                    issue.EvidenceNotes = "authentication mode='Windows' detected.";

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
