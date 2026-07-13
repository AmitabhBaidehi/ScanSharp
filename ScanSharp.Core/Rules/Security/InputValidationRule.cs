using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.Security
{
    /// <summary>
    /// CR027 — Validate user inputs.
    /// Detection: [ROSLYN-AST] for cs | [REGEX] for aspx.
    /// Finds any accesses of Request.QueryString, Request.Form, or Request.Params
    /// and ensures the surrounding method has some validation check before processing.
    /// </summary>
    public class InputValidationRule : CodeReviewRuleBase
    {
        private static readonly string[] RequestSources = { "QueryString", "Form", "Params" };

        private static readonly Regex ValidatorRegex = new Regex(
            @"<(asp:RequiredFieldValidator|asp:RegularExpressionValidator|asp:CompareValidator|asp:CustomValidator)", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR027";

        /// <inheritdoc/>
        public override string Description => "Validate user inputs.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Validate all data from Request.QueryString, Request.Form, and Request.Params before usage.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.CSharp || fileType == FileTypeTokens.Aspx;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.FileType == FileTypeTokens.CSharp && context.SyntaxTree != null)
            {
                var root = context.SyntaxTree.GetRoot();
                var memberAccesses = root.DescendantNodes().OfType<MemberAccessExpressionSyntax>();

                foreach (var access in memberAccesses)
                {
                    if (IsRequestAccess(access))
                    {
                        // Potential missing validation check heuristic:
                        // Find the enclosing method and look for any null check or validation calls nearby.
                        var method = access.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                        if (method != null && !HasValidation(method))
                        {
                            var line = access.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                            issues.Add(CreateIssue(context, line, 
                                methodName: method.Identifier.Text,
                                description: $"Missing input validation for data from Request.{access.Name}."));
                        }
                    }
                }
            }
            else if (context.FileType == FileTypeTokens.Aspx)
            {
                // Simple aspx check: are there aspx validators for inputs?
                bool hasInputs = context.RawContent.Contains("<asp:TextBox") || context.RawContent.Contains("<asp:DropDownList");
                bool hasValidator = ValidatorRegex.IsMatch(context.RawContent);

                if (hasInputs && !hasValidator)
                    issues.Add(CreateIssue(context, 1, description: "Aspx page has inputs but lacks validation controls (RequiredFieldValidator, etc.)."));
            }

            return issues;
        }

        private static bool IsRequestAccess(MemberAccessExpressionSyntax access)
        {
            var text = access.Name.ToString();
            return RequestSources.Contains(text) && access.Expression.ToString().EndsWith("Request");
        }

        private static bool HasValidation(MethodDeclarationSyntax method)
        {
            var text = method.Body?.ToString() ?? "";
            return text.Contains("null") || text.Contains("string.IsNullOr") || text.Contains("Validate") || text.Contains("TryParse");
        }
    }
}
