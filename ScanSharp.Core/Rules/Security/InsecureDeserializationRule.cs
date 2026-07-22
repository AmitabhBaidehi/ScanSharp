using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR099 — Insecure Deserialization (BinaryFormatter / TypeNameHandling.All).
    /// Finds usage of BinaryFormatter.Deserialize or dangerous Newtonsoft.Json TypeNameHandling settings.
    /// </summary>
    public class InsecureDeserializationRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR099";

        /// <inheritdoc/>
        public override string Description => "Insecure deserialization detected: BinaryFormatter or dangerous TypeNameHandling settings in Newtonsoft.Json.";

        /// <inheritdoc/>
        protected override string Recommendation => "Avoid BinaryFormatter (deprecated and insecure). Use System.Text.Json or Newtonsoft.Json with TypeNameHandling.None.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Critical;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            // 1. Check for BinaryFormatter instantiation or Deserialize call
            var objectCreations = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();
            foreach (var creation in objectCreations)
            {
                var typeStr = creation.Type.ToString();
                if (typeStr == "BinaryFormatter" || typeStr.EndsWith(".BinaryFormatter"))
                {
                    var lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: "Insecure deserialization: instantiation of 'BinaryFormatter' detected. Use safe serializers like System.Text.Json."));
                }
            }

            // 2. Check for TypeNameHandling.All / Auto / Objects in Newtonsoft.Json
            var memberAccesses = root.DescendantNodes().OfType<MemberAccessExpressionSyntax>();
            foreach (var access in memberAccesses)
            {
                var accessStr = access.ToString();
                if (accessStr == "TypeNameHandling.All" || accessStr == "TypeNameHandling.Auto" || accessStr == "TypeNameHandling.Objects")
                {
                    var lineNum = access.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: $"Insecure deserialization setting '{accessStr}' in Newtonsoft.Json allows arbitrary type instantiation. Use TypeNameHandling.None."));
                }
            }

            return issues;
        }
    }
}
