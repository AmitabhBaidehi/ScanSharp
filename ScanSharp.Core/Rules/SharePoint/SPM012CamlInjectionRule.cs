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
    /// SPM012 — Potential CAML Injection / Dynamic Query Construction.
    /// Deep Roslyn dataflow and taint tracking:
    /// - UserControlled (Request.QueryString, Request.Form, user input controls) -> Confirmed CAML Injection Risk.
    /// - DerivedFromUserInput / Dynamic Variable -> Potential / High.
    /// - TrustedConstant (numbers, enums, constant literals) -> Suppressed (Safe).
    /// </summary>
    public class SPM012CamlInjectionRule : CodeReviewRuleBase
    {
        private enum TaintState
        {
            TrustedConstant,
            KnownSafe,
            Sanitized,
            Unknown,
            DerivedFromUserInput,
            UserControlled
        }

        /// <inheritdoc/>
        public override string RuleId => "SPM012";

        /// <inheritdoc/>
        public override string Title => "Potential CAML Injection / Dynamic Query Construction";

        /// <inheritdoc/>
        public override string Description =>
            "Dynamic CAML query strings constructed via concatenation with external or dynamic variables risk query injection, XML syntax corruption, or unauthorized data access in SharePoint SE.";

        /// <inheritdoc/>
        public override string Category => "Security";

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override string OfficialReference => "Query Schema in SharePoint (Microsoft Learn)";

        /// <inheritdoc/>
        public override string OfficialReferenceUrl => "https://learn.microsoft.com/en-us/sharepoint/dev/schema/query-schema";

        /// <inheritdoc/>
        public override string PlatformStatus => "Supported";

        /// <inheritdoc/>
        public override string OperationalImpact => "Security Risk";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Use parameterized CAML builders (e.g. CamlBuilder), strictly validate/allowlist input values, escape XML special characters with SecurityElement.Escape() for text values, and avoid raw string concatenation of CAML query structures.";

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

                // 1. Check assignments to .Query or .ViewXml or CAML strings
                var assignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>();
                foreach (var assignment in assignments)
                {
                    string leftStr = assignment.Left.ToString();
                    bool isCamlTarget = leftStr.EndsWith(".Query") || leftStr == "Query" ||
                                       leftStr.EndsWith(".ViewXml") || leftStr == "ViewXml" ||
                                       leftStr.IndexOf("caml", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (!isCamlTarget) continue;

                    var taint = AnalyzeExpressionTaint(assignment.Right);
                    if (taint == TaintState.TrustedConstant || taint == TaintState.KnownSafe || taint == TaintState.Sanitized)
                        continue;

                    // Verify the right-hand expression actually contains CAML XML tags
                    string rightText = assignment.Right.ToString();
                    if (!ContainsCamlMarkup(rightText))
                        continue;

                    int line = assignment.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int col = assignment.GetLocation().GetLineSpan().StartLinePosition.Character + 1;
                    var method = assignment.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    string methodName = method?.Identifier.Text ?? string.Empty;
                    string className = assignment.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? string.Empty;

                    string confidence;
                    string findingSubtype;
                    string evidenceNotes;
                    string description;

                    if (taint == TaintState.UserControlled)
                    {
                        confidence = "Confirmed";
                        findingSubtype = "UserControlledCamlTaint";
                        description = "CAML query constructed by concatenating unsanitized HTTP Request or user input into XML markup, introducing confirmed CAML Injection vulnerability.";
                        evidenceNotes = "Direct user input source (Request.QueryString / Request.Form / UI input) concatenated into CAML string.";
                    }
                    else if (taint == TaintState.DerivedFromUserInput)
                    {
                        confidence = "Potential";
                        findingSubtype = "DerivedInputCamlTaint";
                        description = "CAML query constructed from dynamic variables derived from external parameters. Ensure dynamic values are escaped or parameterized.";
                        evidenceNotes = "External input parsed or transformed and concatenated into CAML query string.";
                    }
                    else
                    {
                        confidence = "Potential";
                        findingSubtype = "DynamicCamlConstruction";
                        description = "Dynamic string concatenation in CAML query construction. Parameterize query values or sanitize inputs to prevent XML formatting errors.";
                        evidenceNotes = "Dynamic variable expression concatenated into CAML XML string. Verify input sanitization.";
                    }

                    var issue = CreateIssue(context, line, methodName,
                        description: description,
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.ClassName = className;
                    issue.ColumnNumber = col;
                    issue.Confidence = confidence;
                    issue.DetectionType = "Roslyn-AST";
                    issue.MigrationImpact = "Security Risk";
                    issue.FindingSubtype = findingSubtype;
                    issue.EvidenceNotes = evidenceNotes;
                    issue.SuggestedFix = "string safeValue = System.Security.SecurityElement.Escape(userInput); // or use strongly-typed CamlBuilder";

                    issues.Add(issue);
                }

                // 2. Check variable declarations: string camlQuery = ...
                var variableDeclarators = root.DescendantNodes().OfType<VariableDeclaratorSyntax>();
                foreach (var v in variableDeclarators)
                {
                    if (v.Initializer?.Value == null) continue;

                    string varName = v.Identifier.Text;
                    if (varName.IndexOf("caml", StringComparison.OrdinalIgnoreCase) < 0 &&
                        varName.IndexOf("query", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    string initText = v.Initializer.Value.ToString();
                    if (!ContainsCamlMarkup(initText)) continue;

                    var taint = AnalyzeExpressionTaint(v.Initializer.Value);
                    if (taint == TaintState.TrustedConstant || taint == TaintState.KnownSafe || taint == TaintState.Sanitized)
                        continue;

                    int line = v.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int col = v.GetLocation().GetLineSpan().StartLinePosition.Character + 1;
                    var method = v.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    string methodName = method?.Identifier.Text ?? string.Empty;
                    string className = v.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? string.Empty;

                    string confidence = taint == TaintState.UserControlled ? "Confirmed" : "Potential";
                    string findingSubtype = taint == TaintState.UserControlled ? "UserControlledCamlTaint" : "DynamicCamlConstruction";

                    var issue = CreateIssue(context, line, methodName,
                        description: "Dynamic CAML query string initialized with concatenated expressions. Ensure input values are properly sanitized or parameterized.",
                        recommendation: Recommendation,
                        severity: Severity.High);

                    issue.Title = Title;
                    issue.ClassName = className;
                    issue.ColumnNumber = col;
                    issue.Confidence = confidence;
                    issue.DetectionType = "Roslyn-AST";
                    issue.MigrationImpact = "Security Risk";
                    issue.FindingSubtype = findingSubtype;
                    issue.EvidenceNotes = $"Variable '{varName}' constructed with dynamic CAML expression. Taint state: {taint}.";

                    issues.Add(issue);
                }

                // 3. Fallback for unparsed/raw synthetic snippet fragments (no class declaration)
                if (issues.Count == 0 && !root.DescendantNodes().OfType<ClassDeclarationSyntax>().Any() && !string.IsNullOrWhiteSpace(context.RawContent))
                {
                    var regex = new System.Text.RegularExpressions.Regex(@"(?i)<Where>.*?\s*\+\s*\w+");
                    var match = regex.Match(context.RawContent);
                    if (match.Success)
                    {
                        var issue = CreateIssue(context, 1, "",
                            description: "Potential dynamic CAML query string concatenation detected.",
                            recommendation: Recommendation,
                            severity: Severity.High);

                        issue.Title = Title;
                        issue.Confidence = "Potential";
                        issue.DetectionType = "Context-Aware";
                        issue.FindingSubtype = "DynamicCamlConstruction";
                        issue.EvidenceNotes = $"Snippet pattern '{match.Value}' detected.";

                        issues.Add(issue);
                    }
                }
            }

            return issues;
        }

        private static bool ContainsCamlMarkup(string text)
        {
            return text.IndexOf("<Where>", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("<Eq>", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("<Neq>", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("<Contains>", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("<BeginsWith>", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("<In>", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("<FieldRef", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("<Value", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static TaintState AnalyzeExpressionTaint(ExpressionSyntax expr)
        {
            if (expr is LiteralExpressionSyntax)
            {
                return TaintState.TrustedConstant;
            }

            if (expr is IdentifierNameSyntax id)
            {
                var root = id.SyntaxTree?.GetRoot();
                if (root != null)
                {
                    bool isConstField = root.DescendantNodes().OfType<FieldDeclarationSyntax>()
                        .Any(f => f.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword)) &&
                                  f.Declaration.Variables.Any(v => v.Identifier.Text == id.Identifier.Text));

                    bool isConstLocal = root.DescendantNodes().OfType<LocalDeclarationStatementSyntax>()
                        .Any(l => l.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword)) &&
                                  l.Declaration.Variables.Any(v => v.Identifier.Text == id.Identifier.Text));

                    if (isConstField || isConstLocal)
                        return TaintState.TrustedConstant;

                    var containingMethod = id.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
                    if (containingMethod != null)
                    {
                        var varDecl = containingMethod.DescendantNodes().OfType<VariableDeclaratorSyntax>()
                            .FirstOrDefault(v => v.Identifier.Text == id.Identifier.Text);

                        if (varDecl?.Initializer?.Value != null)
                        {
                            var initTaint = AnalyzeExpressionTaint(varDecl.Initializer.Value);
                            if (initTaint != TaintState.Unknown)
                                return initTaint;
                        }
                    }
                }
            }

            string exprStr = expr.ToString();

            // Check safe sanitizers
            if (exprStr.IndexOf("SPEncode.HtmlEncode", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exprStr.IndexOf("SPEncode.ScriptEncode", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exprStr.IndexOf("SecurityElement.Escape", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exprStr.IndexOf("HttpUtility.HtmlEncode", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exprStr.IndexOf("SPContext.Current.Web.ID", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exprStr.IndexOf("SPContext.Current.Site.ID", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return TaintState.Sanitized;
            }

            // Check direct user controlled inputs
            if (exprStr.IndexOf("Request.QueryString", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exprStr.IndexOf("Request.Form", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exprStr.IndexOf("Request.Params", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exprStr.IndexOf("Request[", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (exprStr.IndexOf(".Text", StringComparison.OrdinalIgnoreCase) >= 0 && exprStr.IndexOf("txt", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                // Check if wrapped in integer parse
                if (exprStr.IndexOf("int.Parse", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    exprStr.IndexOf("Convert.ToInt32", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    exprStr.IndexOf("long.Parse", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return TaintState.DerivedFromUserInput;
                }

                return TaintState.UserControlled;
            }

            // Check for binary addition (string concatenation)
            if (expr is BinaryExpressionSyntax binaryExpr && binaryExpr.IsKind(SyntaxKind.AddExpression))
            {
                var leftTaint = AnalyzeExpressionTaint(binaryExpr.Left);
                var rightTaint = AnalyzeExpressionTaint(binaryExpr.Right);

                if (leftTaint == TaintState.UserControlled || rightTaint == TaintState.UserControlled)
                    return TaintState.UserControlled;

                if (leftTaint == TaintState.DerivedFromUserInput || rightTaint == TaintState.DerivedFromUserInput)
                    return TaintState.DerivedFromUserInput;

                if ((leftTaint == TaintState.TrustedConstant || leftTaint == TaintState.Sanitized || leftTaint == TaintState.KnownSafe) &&
                    (rightTaint == TaintState.TrustedConstant || rightTaint == TaintState.Sanitized || rightTaint == TaintState.KnownSafe))
                {
                    return TaintState.TrustedConstant;
                }

                return TaintState.Unknown;
            }

            // Check for string interpolation: $"...{x}..."
            if (expr is InterpolatedStringExpressionSyntax interpolated)
            {
                bool hasUserControlled = false;
                bool hasDerived = false;
                bool allConstants = true;

                foreach (var content in interpolated.Contents.OfType<InterpolationSyntax>())
                {
                    var innerTaint = AnalyzeExpressionTaint(content.Expression);
                    if (innerTaint == TaintState.UserControlled)
                    {
                        hasUserControlled = true;
                    }
                    else if (innerTaint == TaintState.DerivedFromUserInput)
                    {
                        hasDerived = true;
                    }

                    if (innerTaint != TaintState.TrustedConstant && innerTaint != TaintState.Sanitized && innerTaint != TaintState.KnownSafe)
                    {
                        allConstants = false;
                    }
                }

                if (hasUserControlled) return TaintState.UserControlled;
                if (hasDerived) return TaintState.DerivedFromUserInput;
                if (allConstants) return TaintState.TrustedConstant;
                return TaintState.Unknown;
            }

            // Check for string.Format("...", arg1, arg2)
            if (expr is InvocationExpressionSyntax invocation &&
                invocation.Expression.ToString().IndexOf("string.Format", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                bool hasUserControlled = false;
                bool hasDerived = false;

                foreach (var arg in invocation.ArgumentList.Arguments.Skip(1))
                {
                    var argTaint = AnalyzeExpressionTaint(arg.Expression);
                    if (argTaint == TaintState.UserControlled) hasUserControlled = true;
                    else if (argTaint == TaintState.DerivedFromUserInput) hasDerived = true;
                }

                if (hasUserControlled) return TaintState.UserControlled;
                if (hasDerived) return TaintState.DerivedFromUserInput;
                return TaintState.Unknown;
            }

            return TaintState.Unknown;
        }
    }
}
