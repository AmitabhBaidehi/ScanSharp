using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace ScanSharp.Core.Rules.SharePoint
{
    /// <summary>
    /// SPM014 — MachineKey ViewState Validation Hazard.
    /// XML-aware configuration analysis:
    /// - Flags weak/deprecated algorithms (validation="SHA1", validation="MD5", decryption="3DES", decryption="DES").
    /// - Flags hardcoded static keys (validationKey="[HEX]", decryptionKey="[HEX]").
    /// - Recognizes secure/compliant configurations (validation="HMACSHA256", decryption="AES", AutoGenerate).
    /// </summary>
    public class SPM014MachineKeyRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SPM014";

        /// <inheritdoc/>
        public override string Title => "MachineKey ViewState Validation Hazard";

        /// <inheritdoc/>
        public override string Description =>
            "Static, hardcoded, or weak machineKey configurations (SHA1/3DES) enable ViewState tampering and remote deserialization attacks.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override string OfficialReference => "machineKey Element (ASP.NET Settings Schema) (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/previous-versions/dotnet/netframework-4.0/w8h3skw9(v=vs.100)";

        /// <inheritdoc/>
        public override string PlatformStatus => "Supported but discouraged";

        /// <inheritdoc/>
        public override string OperationalImpact => "Security Risk";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Configure auto-generated machineKey with SHA256/AES encryption in SharePoint SE web.config: validation=\"HMACSHA256\" decryption=\"AES\" validationKey=\"AutoGenerate,IsolateApps\".";

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) =>
            fileType == FileTypeTokens.Config || fileType == FileTypeTokens.Xml;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context == null || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            if (context.RawContent.IndexOf("<machineKey", StringComparison.OrdinalIgnoreCase) < 0)
                return issues;

            try
            {
                var doc = XDocument.Parse(context.RawContent, LoadOptions.SetLineInfo);
                var machineKeyElements = doc.Descendants("machineKey");

                foreach (var el in machineKeyElements)
                {
                    var lineInfo = (System.Xml.IXmlLineInfo)el;
                    int lineNumber = lineInfo?.HasLineInfo() == true ? lineInfo.LineNumber : 1;
                    int colNumber = lineInfo?.HasLineInfo() == true ? lineInfo.LinePosition : 1;

                    string validation = el.Attribute("validation")?.Value ?? string.Empty;
                    string decryption = el.Attribute("decryption")?.Value ?? string.Empty;
                    string validationKey = el.Attribute("validationKey")?.Value ?? string.Empty;
                    string decryptionKey = el.Attribute("decryptionKey")?.Value ?? string.Empty;

                    bool isWeakValidation = validation.Equals("SHA1", StringComparison.OrdinalIgnoreCase) ||
                                            validation.Equals("MD5", StringComparison.OrdinalIgnoreCase) ||
                                            validation.Equals("3DES", StringComparison.OrdinalIgnoreCase);

                    bool isWeakDecryption = decryption.Equals("DES", StringComparison.OrdinalIgnoreCase) ||
                                            decryption.Equals("3DES", StringComparison.OrdinalIgnoreCase) ||
                                            decryption.Equals("RC2", StringComparison.OrdinalIgnoreCase);

                    bool isHardcodedValidationKey = !string.IsNullOrWhiteSpace(validationKey) &&
                                                    !validationKey.StartsWith("AutoGenerate", StringComparison.OrdinalIgnoreCase) &&
                                                    validationKey.Length >= 16;

                    bool isHardcodedDecryptionKey = !string.IsNullOrWhiteSpace(decryptionKey) &&
                                                    !decryptionKey.StartsWith("AutoGenerate", StringComparison.OrdinalIgnoreCase) &&
                                                    decryptionKey.Length >= 16;

                    if (isWeakValidation || isWeakDecryption || isHardcodedValidationKey || isHardcodedDecryptionKey)
                    {
                        string confidence = (isHardcodedValidationKey || isHardcodedDecryptionKey) ? "Confirmed" : "High";
                        string subtype = isHardcodedValidationKey ? "HardcodedStaticMachineKey" : "WeakMachineKeyAlgorithm";

                        var issue = CreateIssue(context, lineNumber, "",
                            description: "Insecure or static machineKey configuration detected in web.config. Weak hashing/encryption algorithms or hardcoded cryptographic keys allow ViewState forgery.",
                            recommendation: Recommendation,
                            severity: Severity.High);

                        issue.Title = Title;
                        issue.ColumnNumber = colNumber;
                        issue.Confidence = confidence;
                        issue.DetectionType = "Context-Aware";
                        issue.MigrationImpact = "High security risk. Insecure machineKey enables ASP.NET ViewState tampering and remote code execution vulnerabilities in SharePoint SE.";
                        issue.FindingSubtype = subtype;
                        issue.EvidenceNotes = $"validation='{validation}', decryption='{decryption}', staticValidationKey={isHardcodedValidationKey}, staticDecryptionKey={isHardcodedDecryptionKey}.";
                        issue.SuggestedFix = "<machineKey validation=\"HMACSHA256\" decryption=\"AES\" validationKey=\"AutoGenerate,IsolateApps\" decryptionKey=\"AutoGenerate,IsolateApps\" />";

                        issues.Add(issue);
                    }
                }
            }
            catch
            {
                // Fallback line scanner for malformed XML fragments
                int index = context.RawContent.IndexOf("<machineKey", StringComparison.OrdinalIgnoreCase);
                if (index >= 0 && (context.RawContent.IndexOf("decryptionKey=", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  context.RawContent.IndexOf("validation=\"SHA1\"", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    int line = GetLineNumber(context.RawContent, index);
                    var issue = CreateIssue(context, line, "",
                        description: "Static or weak machineKey configuration detected.",
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.Confidence = "Potential";
                    issue.DetectionType = "Context-Aware";
                    issue.FindingSubtype = "MachineKeyConfigurationReview";
                    issue.EvidenceNotes = "machineKey element with static key or weak algorithm pattern detected in config.";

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
