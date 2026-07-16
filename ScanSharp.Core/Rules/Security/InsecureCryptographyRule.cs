using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR098 — Usage of weak cryptographic algorithms, insecure randomness, or static salts/IVs.
    /// </summary>
    public class InsecureCryptographyRule : CodeReviewRuleBase
    {
        private static readonly string[] WeakAlgos = 
        { 
            "MD5", "SHA1", "DES", "RC2", "MD5CryptoServiceProvider", 
            "SHA1CryptoServiceProvider", "DESCryptoServiceProvider", "RC2CryptoServiceProvider" 
        };

        /// <inheritdoc/>
        public override string RuleId => "CR098";

        /// <inheritdoc/>
        public override string Description => "Usage of weak/insecure cryptographic algorithms or random number generators.";

        /// <inheritdoc/>
        protected override string Recommendation => "Use secure cryptographic algorithms (e.g., SHA256, SHA512, AES) and secure randomness (RandomNumberGenerator).";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            // 1. Weak algorithm creation (new WeakAlgo() or WeakAlgo.Create())
            var objectCreations = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>();
            foreach (var creation in objectCreations)
            {
                var typeStr = creation.Type.ToString();
                if (WeakAlgos.Any(algo => typeStr.Contains(algo)))
                {
                    var lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: $"Insecure cryptography: usage of weak algorithm '{typeStr}'. Use SHA256/AES instead."));
                }
            }

            var invocations = root.DescendantNodes().OfType<InvocationExpressionSyntax>();
            foreach (var inv in invocations)
            {
                var exprStr = inv.Expression.ToString();
                if (WeakAlgos.Any(algo => exprStr.StartsWith(algo + ".") && exprStr.EndsWith(".Create")))
                {
                    var lineNum = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: $"Insecure cryptography: instantiation of weak algorithm via '{exprStr}'. Use SHA256/AES instead."));
                }
            }

            // 2. System.Random for security-sensitive contexts
            foreach (var creation in objectCreations)
            {
                var typeStr = creation.Type.ToString();
                if (typeStr == "Random" || typeStr == "System.Random")
                {
                    var variableDeclarator = creation.Ancestors().OfType<VariableDeclaratorSyntax>().FirstOrDefault();
                    if (variableDeclarator != null)
                    {
                        var varName = variableDeclarator.Identifier.ValueText.ToLower();
                        if (varName.Contains("key") || varName.Contains("pass") || varName.Contains("token") || 
                            varName.Contains("salt") || varName.Contains("secret") || varName.Contains("crypt"))
                        {
                            var lineNum = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, lineNum, 
                                description: "Insecure randomness: System.Random used for security-sensitive variable. Use RandomNumberGenerator instead."));
                        }
                    }
                }
            }

            // 3. Static/hardcoded encryption IV or salt
            var variables = root.DescendantNodes().OfType<VariableDeclaratorSyntax>();
            foreach (var variable in variables)
            {
                var name = variable.Identifier.ValueText.ToLower();
                if (name == "iv" || name == "salt" || name.EndsWith("iv") || name.EndsWith("salt"))
                {
                    var initializer = variable.Initializer;
                    if (initializer != null)
                    {
                        var valueStr = initializer.Value.ToString();
                        if (initializer.Value is LiteralExpressionSyntax || valueStr.Contains("new byte[]"))
                        {
                            var lineNum = variable.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, lineNum, 
                                description: "Potential security risk: hardcoded/static IV or salt. Generate dynamically using cryptographic APIs."));
                        }
                    }
                }
            }

            return issues;
        }
    }
}
