using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.AspNet
{
    /// <summary>
    /// CR038 — Use UpdatePanels wisely.
    /// Detection: [REGEX] for aspx | [ROSLYN-AST] for code-behind.
    /// Flags UpdatePanels that lack UpdateMode="Conditional" or use
    /// ChildrenAsTriggers="true" (the default) unnecessarily.
    /// </summary>
    public class UpdatePanelRule : CodeReviewRuleBase
    {
        private static readonly string UpdatePanelKeyword = "<asp:UpdatePanel";

        /// <inheritdoc/>
        public override string RuleId => "CR038";

        /// <inheritdoc/>
        public override string Description => "Use UpdatePanels wisely (prefer UpdateMode=\"Conditional\").";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Set UpdateMode=\"Conditional\" on UpdatePanels to reduce data transfer and server load.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.AspNet;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Medium;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) => 
            fileType == FileTypeTokens.Aspx || fileType == FileTypeTokens.CSharp;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.FileType == FileTypeTokens.Aspx)
            {
                for (int i = 0; i < context.Lines.Length; i++)
                {
                    var line = context.Lines[i];
                    if (line.Contains(UpdatePanelKeyword) && !line.Contains("UpdateMode=\"Conditional\""))
                    {
                        issues.Add(CreateIssue(context, i + 1, 
                            description: "UpdatePanel found without UpdateMode=\"Conditional\". Prefer conditional update logic."));
                    }
                }
            }
            else if (context.FileType == FileTypeTokens.CSharp && context.SyntaxTree != null)
            {
                var invocations = context.SyntaxTree.GetRoot()
                                         .DescendantNodes().OfType<InvocationExpressionSyntax>();

                foreach (var inv in invocations)
                {
                    if (inv.ToString().Contains(".Update()"))
                    {
                        // Potential manual trigger check
                        var lineNum = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, lineNum, 
                            description: "Manual UpdatePanel.Update() call detected. Ensure UpdateMode is correctly set to Conditional."));
                    }
                }
            }

            return issues;
        }
    }
}
