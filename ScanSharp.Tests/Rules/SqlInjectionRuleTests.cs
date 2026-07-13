using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ScanSharp.Core.Models;
using ScanSharp.Core.Rules.Security;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Rules
{
    /// <summary>
    /// Tests for CR023 — SqlInjectionRule.
    /// Verifies that SQL string concatenation and interpolation are detected.
    /// </summary>
    public class SqlInjectionRuleTests
    {
        private readonly SqlInjectionRule _rule = new SqlInjectionRule();

        private FileContext BuildCSharpContext(string code, string fileName = "Test.cs")
        {
            var tree = CSharpSyntaxTree.ParseText(code,
                new CSharpParseOptions(LanguageVersion.Latest), path: fileName);

            var compilation = CSharpCompilation.Create(
                assemblyName: "TestAssembly",
                syntaxTrees: new SyntaxTree[] { tree },
                references: new MetadataReference[]
                {
                    MetadataReference.CreateFromFile(typeof(object).Assembly.Location)
                },
                options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var model = compilation.GetSemanticModel(tree);
            var lines = code.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

            return new FileContext
            {
                FilePath      = @"C:\Test\" + fileName,
                FileName      = fileName,
                ProjectName   = "TestProject",
                FileType      = FileTypeTokens.CSharp,
                RawContent    = code,
                Lines         = lines,
                SyntaxTree    = tree,
                SemanticModel = model
            };
        }

        [Fact]
        public void Detects_SqlConcatenation_WithPlusOperator()
        {
            // Arrange
            var code = @"
using System;
public class Repo
{
    public void Get(string userId)
    {
        var sql = ""SELECT * FROM Users WHERE Id = "" + userId;
    }
}";
            var context = BuildCSharpContext(code);

            // Act
            var issues = _rule.Analyze(context);

            // Assert
            Assert.NotEmpty(issues);
            Assert.All(issues, i => Assert.Equal("CR023", i.RuleId));
            Assert.All(issues, i => Assert.Equal(Severity.Critical, i.Severity));
        }

        [Fact]
        public void Detects_SqlInterpolation()
        {
            var code = @"
using System;
public class Repo
{
    public void Get(string userName)
    {
        var sql = $""SELECT * FROM Users WHERE Name = '{userName}'"";
    }
}";
            var context = BuildCSharpContext(code);
            var issues = _rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("interpolation"));
        }

        [Fact]
        public void NoIssues_WhenNoSqlConcatenation()
        {
            var code = @"
using System;
public class Repo
{
    public void Get()
    {
        var name = ""hello"" + "" world"";
        var sql = ""SELECT * FROM Users WHERE Id = @id"";
    }
}";
            var context = BuildCSharpContext(code);
            var issues = _rule.Analyze(context);

            Assert.Empty(issues);
        }

        [Fact]
        public void AppliesTo_CSharpOnly()
        {
            Assert.True(_rule.AppliesTo(FileTypeTokens.CSharp));
            Assert.False(_rule.AppliesTo(FileTypeTokens.Js));
            Assert.False(_rule.AppliesTo(FileTypeTokens.Config));
        }

        [Theory]
        [InlineData("SELECT")]
        [InlineData("INSERT")]
        [InlineData("UPDATE")]
        [InlineData("DELETE")]
        public void Detects_AllSqlKeywords(string keyword)
        {
            var code = $@"
using System;
public class Repo
{{
    public void Run(string val)
    {{
        var sql = ""{keyword} FROM Table WHERE Col = "" + val;
    }}
}}";
            var context = BuildCSharpContext(code);
            var issues = _rule.Analyze(context);

            Assert.NotEmpty(issues);
        }

        [Fact]
        public void Returns_Empty_WhenSyntaxTreeIsNull()
        {
            var context = new FileContext
            {
                FilePath    = @"C:\Test\NoTree.cs",
                FileName    = "NoTree.cs",
                ProjectName = "TestProject",
                FileType    = FileTypeTokens.CSharp,
                RawContent  = "some code",
                Lines       = new[] { "some code" },
                SyntaxTree  = null
            };

            var issues = _rule.Analyze(context);
            Assert.Empty(issues);
        }
    }
}
