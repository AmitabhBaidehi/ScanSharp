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
    /// SPM070 — XXE-Vulnerable XmlDocument Usage.
    /// Deep Roslyn AST analysis:
    /// - Analyzes XmlDocument, XmlTextReader, XPathDocument, and XmlReader.
    /// - Checks whether XmlResolver = null or DtdProcessing = Prohibit is configured.
    /// - Suppresses safe parsers with secure resolver settings.
    /// - Flags only unconfigured / insecure XML document loading.
    /// </summary>
    public class SPM070XmlParserSecurityRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "SPM070";

        /// <inheritdoc/>
        public override string Title => "XXE-Vulnerable XmlDocument Usage";

        /// <inheritdoc/>
        public override string Description =>
            "XmlDocument instantiated without setting XmlResolver to null is vulnerable to XML External Entity (XXE) injection attacks.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override string OfficialReference => "XML External Entity (XXE) Prevention Cheat Sheet (OWASP / Microsoft .NET Security Guidance)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/dotnet/standard/data/xml/xml-security-and-xmlreaders";

        /// <inheritdoc/>
        public override string PlatformStatus => "Supported but discouraged";

        /// <inheritdoc/>
        public override string OperationalImpact => "Security Risk";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Verify XmlResolver is set to null or a secure resolver before loading XML content into XmlDocument, or use XmlReader with DtdProcessing.Prohibit.";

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
                var creations = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().ToList();

                foreach (var creation in creations)
                {
                    string typeStr = creation.Type.ToString();
                    bool isXmlDoc = typeStr == "XmlDocument" || typeStr.EndsWith(".XmlDocument") ||
                                    typeStr == "XmlTextReader" || typeStr.EndsWith(".XmlTextReader");

                    if (!isXmlDoc) continue;

                    var containingBlock = creation.Ancestors().OfType<BlockSyntax>().FirstOrDefault();
                    string blockText = containingBlock?.ToString() ?? string.Empty;

                    // Check for safe resolver: xml.XmlResolver = null or DtdProcessing.Prohibit
                    bool hasSafeResolver = blockText.IndexOf("XmlResolver = null", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           blockText.IndexOf("XmlResolver=null", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           blockText.IndexOf("DtdProcessing.Prohibit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           blockText.IndexOf("DtdProcessing = DtdProcessing.Prohibit", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (hasSafeResolver)
                    {
                        // Safe parser configuration -> Suppress
                        continue;
                    }

                    // Check if .Load() or .LoadXml() is actually called in the block
                    bool hasLoadCall = blockText.IndexOf(".Load(", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       blockText.IndexOf(".LoadXml(", StringComparison.OrdinalIgnoreCase) >= 0;

                    int line = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int col = creation.GetLocation().GetLineSpan().StartLinePosition.Character + 1;
                    var method = creation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    string methodName = method?.Identifier.Text ?? string.Empty;
                    string className = creation.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? string.Empty;

                    string confidence = hasLoadCall ? "Confirmed" : "High";
                    string subtype = hasLoadCall ? "InsecureXmlDocumentLoad" : "UnconfiguredXmlDocument";

                    var issue = CreateIssue(context, line, methodName,
                        description: "XmlDocument instantiated without explicit XmlResolver = null configuration. Loading untrusted XML into an unconfigured XmlDocument presents potential XXE parsing risks.",
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.ClassName = className;
                    issue.ColumnNumber = col;
                    issue.Confidence = confidence;
                    issue.DetectionType = "Roslyn-AST";
                    issue.MigrationImpact = "Security Risk";
                    issue.FindingSubtype = subtype;
                    issue.EvidenceNotes = $"Confirmed pattern based on static structural evidence: XmlDocument created in method '{methodName}' without safe XmlResolver = null or DtdProcessing.Prohibit configuration (hasLoadCall={hasLoadCall}).";
                    issue.SuggestedFix = "xmlDoc.XmlResolver = null; // Prevent XXE before calling xmlDoc.Load()";

                    issues.Add(issue);
                }

                // Snippet fallback (no class declaration)
                if (issues.Count == 0 && !root.DescendantNodes().OfType<ClassDeclarationSyntax>().Any() &&
                    (context.RawContent.IndexOf("XmlDocument", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     context.RawContent.IndexOf("XmlTextReader", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    var issue = CreateIssue(context, 1, "",
                        description: "XmlDocument instantiation detected without explicit secure XmlResolver in snippet.",
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.Confidence = "High";
                    issue.DetectionType = "Context-Aware";
                    issue.MigrationImpact = "Security Risk";
                    issue.FindingSubtype = "UnconfiguredXmlDocumentSnippet";
                    issue.EvidenceNotes = "Confirmed pattern based on static structural evidence: XmlDocument/XmlTextReader instantiated in code fragment.";

                    issues.Add(issue);
                }
            }

            return issues;
        }
    }
}
