using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Rules.DeadCode
{
    /// <summary>
    /// CR009 — Commented code blocks must be removed.
    /// Detection: [ROSLYN-AST] for cs | [REGEX] for aspx/js.
    /// Finds comments containing code-like patterns (e.g. semicolons, curly braces, assignments).
    /// </summary>
    public class CommentedCodeRule : CodeReviewRuleBase
    {
        private static readonly Regex CodePattern = new Regex(@"[;{}=()]", RegexOptions.Compiled);

        /// <inheritdoc/>
        public override string RuleId => "CR009";

        /// <inheritdoc/>
        public override string Description => "Commented code blocks must be removed.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Remove commented-out code. Rely on source control history if you need to recover deleted logic.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.DeadCode;

        /// <inheritdoc/>
        public override Severity Severity => Severity.Low;

        /// <inheritdoc/>
        public override bool AppliesTo(string fileType) =>
            fileType == FileTypeTokens.CSharp ||
            fileType == FileTypeTokens.Aspx ||
            fileType == FileTypeTokens.Js;

        /// <inheritdoc/>
        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.FileType == FileTypeTokens.CSharp && context.SyntaxTree != null)
            {
                var root = context.SyntaxTree.GetRoot();
                var comments = root.DescendantTrivia().Where(t =>
                    t.IsKind(SyntaxKind.SingleLineCommentTrivia) ||
                    t.IsKind(SyntaxKind.MultiLineCommentTrivia));

                foreach (var comment in comments)
                {
                    var text = comment.ToString();
                    if (IsCode(text))
                    {
                        var line = comment.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        issues.Add(CreateIssue(context, line, description: "Detected potential commented-out code block."));
                    }
                }
            }
            else
            {
                // Regex-based check for aspx/js
                for (int i = 0; i < context.Lines.Length; i++)
                {
                    var line = context.Lines[i];
                    if (IsLineCommentedCode(line, context.FileType))
                    {
                        issues.Add(CreateIssue(context, i + 1, description: "Detected potential commented-out code."));
                    }
                }
            }

            return issues;
        }

        private static bool IsCode(string triviaText)
        {
            // Simple heuristic: does the comment text have at least 2 code indicators?
            var results = CodePattern.Matches(triviaText);
            return results.Count > 1;
        }

        private static bool IsLineCommentedCode(string line, string type)
        {
            var trimmed = line.Trim();

            if (type == FileTypeTokens.Js && trimmed.StartsWith("//"))
            {
                return IsCode(trimmed.Substring(2));
            }

            if (type == FileTypeTokens.Aspx && trimmed.StartsWith("<!--") && trimmed.EndsWith("-->"))
            {
                return IsCode(trimmed);
            }

            return false;
        }
    }
}
