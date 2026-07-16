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
    /// CR028 — Prevent XSS.
    /// Detection: [ROSLYN-AST] + [REGEX] — Finds Response.Write() calls where 
    /// the argument is not wrapped in HttpUtility.HtmlEncode() or Server.HtmlEncode().
    /// </summary>
    public class XssPreventionRule : CodeReviewRuleBase
    {
        private static readonly Regex UnencodedWriteRegex = new Regex(
            @"Response\.Write\s*\([^)]*(?!HtmlEncode)", 
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <inheritdoc/>
        public override string RuleId => "CR028";

        /// <inheritdoc/>
        public override string Description => "Response.Write output must be HTML-encoded to prevent XSS.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Wrap output variables in HttpUtility.HtmlEncode() or Server.HtmlEncode() before writing to the response.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Security;

        /// <inheritdoc/>
        public override Severity Severity => Severity.High;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.CSharp || fileType == FileTypeTokens.Aspx || fileType == FileTypeTokens.Js;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.FileType == FileTypeTokens.CSharp)
            {
                if (context.SyntaxTree is null) return issues;
                var root = context.SyntaxTree.GetRoot();

                // 1. Response.Write
                var invocations = root.DescendantNodes().OfType<InvocationExpressionSyntax>();
                foreach (var inv in invocations)
                {
                    var text = inv.ToString();
                    if (text.Contains("Response.Write") && !IsEncoded(text))
                    {
                        if (inv.ArgumentList.Arguments.Count == 1 &&
                            inv.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax)
                        {
                            continue;
                        }

                        var lineNum = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "Possible XSS vulnerability: Output is sent to Response.Write without HTML encoding."));
                    }
                }

                // 2. Control.Text assignments
                var assignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>();
                foreach (var assign in assignments)
                {
                    var leftStr = assign.Left.ToString();
                    var rightStr = assign.Right.ToString();

                    if (leftStr.EndsWith(".Text") && 
                        (rightStr.Contains("Request.QueryString") || rightStr.Contains("Request.Form") || rightStr.Contains("Request[")) &&
                        !IsEncoded(rightStr))
                    {
                        var lineNum = assign.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "Possible XSS vulnerability: Control Text property set directly from Request without HTML encoding."));
                    }
                }
            }
            else if (context.FileType == FileTypeTokens.Aspx)
            {
                var lines = context.Lines;
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (line.Contains("<%=") && (line.Contains("Request.QueryString") || line.Contains("Request.Form") || line.Contains("Request[")))
                    {
                        issues.Add(CreateIssue(context, i + 1, 
                            description: "Possible XSS vulnerability: Unencoded ASPX expression <%= ... %> writing Request input. Use <%: ... %> instead."));
                    }
                }
            }
            else if (context.FileType == FileTypeTokens.Js)
            {
                var lines = context.Lines;
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (line.Contains(".innerHTML") && line.Contains("=") && !Regex.IsMatch(line, @"=\s*['""`].*['""`]\s*;?\s*$"))
                    {
                        issues.Add(CreateIssue(context, i + 1, 
                            description: "Possible XSS vulnerability: Assignment to innerHTML using dynamic unencoded variables."));
                    }
                    if (line.Contains(".html(") && !Regex.IsMatch(line, @"\.html\(\s*['""`].*['""`]\s*\)"))
                    {
                        issues.Add(CreateIssue(context, i + 1, 
                            description: "Possible XSS vulnerability: jQuery .html() call with dynamic unencoded variables."));
                    }
                }
            }

            return issues;
        }

        private static bool IsEncoded(string expression)
        {
            return expression.Contains("HtmlEncode") || 
                   expression.Contains("UrlEncode") ||
                   expression.Contains("AttributeEncode");
        }
    }
}
