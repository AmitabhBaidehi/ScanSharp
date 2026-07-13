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
    /// CR039 — Clean up event handlers.
    /// Detection: [ROSLYN-AST] — Finds any manually attached event handlers 
    /// (+=) without a corresponding detachment (-=) in the Dispose method.
    /// </summary>
    public class EventUnsubscriptionRule : CodeReviewRuleBase
    {
        /// <inheritdoc/>
        public override string RuleId => "CR039";

        /// <inheritdoc/>
        public override string Description => "Detach all event handlers to avoid memory leaks.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Manually detach event handlers in Dispose() for long-lived components or page controls.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.AspNet;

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
            var assignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>();

            var subscriptions = assignments.Where(a => a.Kind() == SyntaxKind.AddAssignmentExpression);
            var unsubscriptions = assignments.Where(a => a.Kind() == SyntaxKind.SubtractAssignmentExpression);

            foreach (var sub in subscriptions)
            {
                var eventName = sub.Left.ToString();
                var handlerName = sub.Right.ToString();

                bool isUnsubscribed = unsubscriptions.Any(u => 
                    u.Left.ToString() == eventName && u.Right.ToString() == handlerName);

                if (!isUnsubscribed)
                {
                    var lineNum = sub.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, 
                        description: $"Detected event subscription ('{eventName} += {handlerName}') without a matching unsubscription."));
                }
            }

            return issues;
        }
    }
}
