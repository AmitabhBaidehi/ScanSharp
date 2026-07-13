using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Complexity
{
    /// <summary>
    /// CR020 — Methods must follow single responsibility.
    /// Detection: [ROSLYN-AST] — Identifies methods that mix more than 2 types of work:
    /// DB Access, File IO, UI interaction, Business logic.
    /// </summary>
    public class SingleResponsibilityRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR020";

        /// <inheritdoc/>
        public override string Description => "Methods must follow single responsibility principle.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Refactor methods to separate UI logic, data access, and business calculations.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Complexity;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree is null) return issues;

            var root = context.SyntaxTree.GetRoot();

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (method.Body == null) continue;

                var detectedWorkTypes = new HashSet<string>();

                var methodInvocations = method.DescendantNodes().OfType<InvocationExpressionSyntax>();

                foreach (var inv in methodInvocations)
                {
                    var fullInv = inv.ToString();

                    if (fullInv.Contains("SqlCommand") || fullInv.Contains("ExecuteQuery") || fullInv.Contains("SqlDataAdapter"))
                        detectedWorkTypes.Add("DB Access");

                    if (fullInv.Contains("File.Read") || fullInv.Contains("File.Write") || fullInv.Contains("StreamReader"))
                        detectedWorkTypes.Add("File I/O");

                    if (fullInv.Contains("Response.Write") || fullInv.Contains("Label.Text") || fullInv.Contains("MessageBox.Show"))
                        detectedWorkTypes.Add("UI Logic");
                }

                // Business logic heuristic: long sequences of calculations or complex if/loops
                if (method.Body.DescendantNodes().Count() > 50) 
                    detectedWorkTypes.Add("Business Logic");

                if (detectedWorkTypes.Count > 2)
                {
                    var lineNum = method.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        methodName: method.Identifier.Text,
                        description: $"Method '{method.Identifier.Text}' mixes responsibilities: {string.Join(", ", detectedWorkTypes)}."));
                }
            }

            return issues;
        }
    }
}
