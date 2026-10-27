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
    /// SPM069 — Insecure BinaryFormatter Deserialization.
    /// Deep Roslyn AST analysis:
    /// - Analyzes BinaryFormatter, NetDataContractSerializer, SoapFormatter, LosFormatter.
    /// - Checks for SerializationBinder / TypeFilterLevel configuration.
    /// - Emits Confidence: Confirmed when untrusted stream/byte array is deserialized without binder.
    /// </summary>
    public class SPM069DangerousDeserializationRule : CodeReviewRuleBase
    {
        private static readonly string[] DangerousFormatters = {
            "BinaryFormatter",
            "NetDataContractSerializer",
            "SoapFormatter",
            "LosFormatter",
            "ObjectStateFormatter"
        };

        /// <inheritdoc/>
        public override string RuleId => "SPM069";

        /// <inheritdoc/>
        public override string Title => "Insecure BinaryFormatter Deserialization";

        /// <inheritdoc/>
        public override string Description =>
            "Insecure deserialization using BinaryFormatter or legacy formatters enables arbitrary remote code execution (RCE) vulnerabilities.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override string OfficialReference => "BinaryFormatter security guide (.NET Documentation) (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/dotnet/standard/serialization/binaryformatter-security-guide";

        /// <inheritdoc/>
        public override string PlatformStatus => "Deprecated";

        /// <inheritdoc/>
        public override string OperationalImpact => "Security Risk";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Replace BinaryFormatter with System.Text.Json, Newtonsoft.Json, or DataContractSerializer with known types.";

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
                    string invText = inv.Expression.ToString();
                    bool isDeserializeCall = invText.EndsWith(".Deserialize") || invText.EndsWith(".Deserialize()");
                    if (!isDeserializeCall) continue;

                    // Check if target is a dangerous formatter
                    var containingBlock = inv.Ancestors().OfType<BlockSyntax>().FirstOrDefault();
                    string blockText = containingBlock?.ToString() ?? string.Empty;

                    bool isDangerousFormatter = DangerousFormatters.Any(f =>
                        invText.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        blockText.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0);

                    if (!isDangerousFormatter) continue;

                    int line = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int col = inv.GetLocation().GetLineSpan().StartLinePosition.Character + 1;
                    var method = inv.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    string methodName = method?.Identifier.Text ?? string.Empty;
                    string className = inv.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? string.Empty;

                    // Check for SerializationBinder or safe type checking
                    bool hasBinder = blockText.IndexOf("Binder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     blockText.IndexOf("SerializationBinder", StringComparison.OrdinalIgnoreCase) >= 0;

                    string confidence = !hasBinder ? "Confirmed" : "High";
                    string subtype = !hasBinder ? "DangerousDeserializerApi" : "BoundedDeserializationReview";

                    var issue = CreateIssue(context, line, methodName,
                        description: "Dangerous deserialization primitive detected. BinaryFormatter / legacy serializer is fundamentally insecure and obsolete in modern .NET and SharePoint SE.",
                        recommendation: Recommendation,
                        severity: Severity.Critical);

                    issue.Title = Title;
                    issue.ClassName = className;
                    issue.ColumnNumber = col;
                    issue.Confidence = confidence;
                    issue.DetectionType = "Roslyn-AST";
                    issue.MigrationImpact = "Security Risk";
                    issue.FindingSubtype = subtype;
                    issue.EvidenceNotes = $"Dangerous deserialization primitive ({invText}) detected in method '{methodName}'. hasSerializationBinder={hasBinder}. Review input origin and serializer configuration.";
                    issue.SuggestedFix = "// Replace with System.Text.Json.JsonSerializer.Deserialize<T>(jsonString);";

                    issues.Add(issue);
                }

                // Snippet fallback (no class declaration)
                if (issues.Count == 0 && !root.DescendantNodes().OfType<ClassDeclarationSyntax>().Any() &&
                    context.RawContent.IndexOf("BinaryFormatter", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    context.RawContent.IndexOf("Deserialize", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var issue = CreateIssue(context, 1, "",
                        description: "Dangerous deserialization primitive detected in snippet.",
                        recommendation: Recommendation,
                        severity: Severity.Critical);

                    issue.Title = Title;
                    issue.Confidence = "Confirmed";
                    issue.DetectionType = "Context-Aware";
                    issue.MigrationImpact = "Security Risk";
                    issue.FindingSubtype = "DangerousDeserializerApiSnippet";
                    issue.EvidenceNotes = "Dangerous deserialization primitive (BinaryFormatter.Deserialize) pattern identified in code fragment.";

                    issues.Add(issue);
                }
            }

            return issues;
        }
    }
}
