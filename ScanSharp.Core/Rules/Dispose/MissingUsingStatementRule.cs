using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Dispose
{
    public class MissingUsingStatementRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR084";
        public override string Description => "Disposable type should be wrapped in a using statement";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.High;

        public override bool AppliesTo(string fileType) => fileType == "cs";

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();

            if (context.SyntaxTree == null) return issues;

            var root = context.SyntaxTree.GetRoot();
            var disposableTypes = new HashSet<string>
            {
                "SqlConnection","SqlCommand","SqlDataAdapter","SqlDataReader",
                "FileStream","StreamReader","StreamWriter","MemoryStream",
                "HttpClient","WebClient","OleDbConnection"
            };
            var declarations = root.DescendantNodes().OfType<LocalDeclarationStatementSyntax>();
            foreach (var decl in declarations)
            {
                var typeName = decl.Declaration.Type.ToString();
                var shortName = typeName.Contains(".") ? typeName.Substring(typeName.LastIndexOf('.') + 1) : typeName;
                if (!disposableTypes.Contains(shortName)) continue;
                bool inUsing = decl.Parent is UsingStatementSyntax ||
                               decl.Parent?.Parent is UsingStatementSyntax;
                if (!inUsing)
                {
                    var line = context.SyntaxTree.GetLineSpan(decl.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, "",
                        $"'{shortName}' implements IDisposable — wrap in using statement",
                        "Wrap the declaration in a using() block"));
                }
            }

            return issues;
        }
    }
}
