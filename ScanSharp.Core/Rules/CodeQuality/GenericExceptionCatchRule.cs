using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Rules.CodeQuality
{
    /// <summary>
    /// CR069 — Catch blocks must not catch generic 'Exception' without re-throwing or logging.
    /// Detection: [ROSLYN-AST] — finds catch clauses that catch 'Exception' (the base type)
    /// and whose block body does not contain 'throw', 'Log', 'Logger', or 'Trace'.
    /// </summary>
    public class GenericExceptionCatchRule : CodeReviewRuleBase
    {
        private static readonly string[] AcceptablePatterns = 
        {
            "throw", "Log", "Logger", "Trace", "Debug.Write", "Console.Write",
            "log.", "logger.", "_logger", "_log"
        };

        /// <inheritdoc/>
        public override string RuleId => "CR069";

        /// <inheritdoc/>
        public override string Description => "Avoid catching generic 'Exception' without re-throwing or logging.";

        /// <inheritdoc/>
        protected override string Recommendation =>
            "Either catch a specific exception type, or re-throw/log the exception. Never silently swallow a generic Exception.";

        /// <inheritdoc/>
        public override string Category => IssueTypeConstants.CodeQuality;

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

            foreach (var catchClause in root.DescendantNodes().OfType<CatchClauseSyntax>())
            {
                // Check if catching generic Exception (or bare catch)
                bool isGenericCatch = false;

                if (catchClause.Declaration == null)
                {
                    // Bare catch {} — always bad
                    isGenericCatch = true;
                }
                else
                {
                    var typeName = catchClause.Declaration.Type.ToString();
                    if (typeName == "Exception" || typeName == "System.Exception")
                    {
                        isGenericCatch = true;
                    }
                }

                if (!isGenericCatch) continue;

                // Check if the catch block contains acceptable handling
                var blockText = catchClause.Block.ToString();
                bool hasHandling = AcceptablePatterns.Any(p => blockText.Contains(p));

                if (!hasHandling)
                {
                    var lineNum = catchClause.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, lineNum,
                        description: "Catching generic 'Exception' without re-throwing or logging. Catch specific exceptions or add proper error handling."));
                }
            }

            return issues;
        }
    }
}
