using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.Performance
{
    /// <summary>
    /// CR095 — Detects synchronous blocking I/O calls inside loops.
    /// </summary>
    public class BlockingIoInLoopRule : CodeReviewRuleBase
    {
        private static readonly string[] BlockingIoKeywords = 
        { 
            "File.ReadAll", "File.WriteAll", "File.Open", "DownloadString", "DownloadData", 
            "UploadString", "UploadData", "Send(", "SendRequest(", "SPWeb", "SPSite"
        };

        /// <inheritdoc/>
        public override string RuleId => "CR095";

        /// <inheritdoc/>
        public override string Description => "Synchronous blocking I/O inside a loop: avoid repeated blocking operations";

        /// <inheritdoc/>
        protected override string Recommendation => "Use asynchronous I/O operations or perform batch I/O outside the loop.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.Performance;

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
            var loops = root.DescendantNodes().Where(node => 
                node is ForStatementSyntax || 
                node is ForEachStatementSyntax || 
                node is WhileStatementSyntax);

            foreach (var loop in loops)
            {
                var body = GetLoopBody(loop);
                if (body == null) continue;

                var text = body.ToString();
                if (BlockingIoKeywords.Any(kw => text.Contains(kw)))
                {
                    var lineNum = loop.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum, description: "Synchronous blocking I/O inside a loop detected. Consider batching or asynchronous methods."));
                }
            }

            return issues;
        }

        private static SyntaxNode GetLoopBody(SyntaxNode loop)
        {
            if (loop is ForStatementSyntax forStmt) return forStmt.Statement;
            if (loop is ForEachStatementSyntax feStmt) return feStmt.Statement;
            if (loop is WhileStatementSyntax whileStmt) return whileStmt.Statement;
            return null;
        }
    }
}
