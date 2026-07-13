using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules.Dispose
{
    public class ClassWithoutDisposeRule : CodeReviewRuleBase
    {
        public override string RuleId => "CR085";
        public override string Description => "Class holds disposable fields but doesn't implement IDisposable";
        public override string Category => IssueTypeConstants.CodeQuality;
        public override Severity Severity => Severity.Medium;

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
            var classes = root.DescendantNodes().OfType<ClassDeclarationSyntax>();
            foreach (var cls in classes)
            {
                var fields = cls.DescendantNodes().OfType<FieldDeclarationSyntax>();
                bool hasDisposableField = fields.Any(f => {
                    var typeName = f.Declaration.Type.ToString();
                    var shortName = typeName.Contains(".") ? 
                        typeName.Substring(typeName.LastIndexOf('.') + 1) : typeName;
                    return disposableTypes.Contains(shortName);
                });
                if (!hasDisposableField) continue;
                bool implementsDisposable = cls.BaseList != null &&
                    cls.BaseList.Types.Any(t => t.Type.ToString() == "IDisposable");
                if (!implementsDisposable)
                {
                    var line = context.SyntaxTree.GetLineSpan(cls.Span).StartLinePosition.Line + 1;
                    issues.Add(CreateIssue(context, line, cls.Identifier.Text,
                        $"Class '{cls.Identifier.Text}' holds disposable resources but doesn't implement IDisposable",
                        "Implement IDisposable and dispose the held resources"));
                }
            }

            return issues;
        }
    }
}
