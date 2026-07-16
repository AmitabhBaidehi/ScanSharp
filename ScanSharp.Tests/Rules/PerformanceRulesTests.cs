using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ScanSharp.Core.Models;
using ScanSharp.Core.Rules.Performance;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Rules
{
    /// <summary>
    /// Verifies the static performance anti-pattern detection rules.
    /// </summary>
    public class PerformanceRulesTests
    {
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

        private FileContext BuildAspxContext(string code, string fileName = "Test.aspx")
        {
            var lines = code.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            return new FileContext
            {
                FilePath      = @"C:\Test\" + fileName,
                FileName      = fileName,
                ProjectName   = "TestProject",
                FileType      = FileTypeTokens.Aspx,
                RawContent    = code,
                Lines         = lines,
                SyntaxTree    = null,
                SemanticModel = null
            };
        }

        // --- NPlusOneQueryRule Tests ---

        [Fact]
        public void NPlusOneQueryRule_Detects_DbCall_InsideLoop()
        {
            var rule = new NPlusOneQueryRule();
            var code = @"
public class TestClass
{
    public void Run()
    {
        for (int i = 0; i < 10; i++)
        {
            var items = dbContext.Items.ToList();
        }
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.RuleId == "CR094");
        }

        [Fact]
        public void NPlusOneQueryRule_NoIssues_OutsideLoop()
        {
            var rule = new NPlusOneQueryRule();
            var code = @"
public class TestClass
{
    public void Run()
    {
        var items = dbContext.Items.ToList();
        for (int i = 0; i < 10; i++)
        {
            int x = i * 2;
        }
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        // --- BlockingIoInLoopRule Tests ---

        [Fact]
        public void BlockingIoInLoopRule_Detects_FileRead_InsideLoop()
        {
            var rule = new BlockingIoInLoopRule();
            var code = @"
public class TestClass
{
    public void Run()
    {
        foreach (var path in paths)
        {
            var text = System.IO.File.ReadAllText(path);
        }
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.RuleId == "CR095");
        }

        [Fact]
        public void BlockingIoInLoopRule_NoIssues_OutsideLoop()
        {
            var rule = new BlockingIoInLoopRule();
            var code = @"
public class TestClass
{
    public void Run()
    {
        var text = System.IO.File.ReadAllText(""config.txt"");
        foreach (var path in paths)
        {
            int x = 0;
        }
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        // --- RepeatedExpensiveCallsRule Tests ---

        [Fact]
        public void RepeatedExpensiveCallsRule_Detects_IdenticalCalls()
        {
            var rule = new RepeatedExpensiveCallsRule();
            var code = @"
public class TestClass
{
    public void Run(int id)
    {
        var name = FetchName(id);
        var details = FetchName(id);
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.RuleId == "CR096");
        }

        [Fact]
        public void RepeatedExpensiveCallsRule_NoIssues_WithCachingKeyword()
        {
            var rule = new RepeatedExpensiveCallsRule();
            var code = @"
public class TestClass
{
    public void Run(int id)
    {
        var cache = new System.Collections.Generic.Dictionary<int, string>();
        var name = FetchName(id);
        var details = FetchName(id);
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        // --- ViewStateSessionBloatRule Tests ---

        [Fact]
        public void ViewStateSessionBloatRule_Detects_SessionBloat_InCSharp()
        {
            var rule = new ViewStateSessionBloatRule();
            var code = @"
public class TestClass
{
    public void Run()
    {
        Session[""Data""] = new System.Data.DataTable();
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.RuleId == "CR097");
        }

        [Fact]
        public void ViewStateSessionBloatRule_Detects_GridViewEnableViewState_InAspx()
        {
            var rule = new ViewStateSessionBloatRule();
            var markup = @"<asp:GridView runat=""server"" ID=""Grid"" EnableViewState=""true"" />";
            var context = BuildAspxContext(markup);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.RuleId == "CR097");
        }

        [Fact]
        public void ViewStateSessionBloatRule_NoIssues_InCleanCode()
        {
            var rule = new ViewStateSessionBloatRule();
            var code = @"
public class TestClass
{
    public void Run()
    {
        Session[""Id""] = 123;
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        [Fact]
        public async System.Threading.Tasks.Task RealScan_ShouldFlagPerformanceAntiPatterns()
        {
            var rulesPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
            var scanner = ScanSharp.Core.Scanner.ScannerFactory.CreateDefault(rulesPath);
            var rootDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", ".."));
            var solutionModel = await scanner.ScanFolderAsync(rootDir);
            var result = await scanner.ScanAsync(solutionModel, new Progress<ScanSharp.Core.Scanner.ScanProgressReport>(_ => {}));

            Assert.NotNull(result.Issues);
            var pIssues = result.Issues.Where(i => i.FileName == "AntiPatternVerification.cs").ToList();

            Assert.Contains(pIssues, i => i.RuleId == "CR094");
            Assert.Contains(pIssues, i => i.RuleId == "CR095");
            Assert.Contains(pIssues, i => i.RuleId == "CR096");
            Assert.Contains(pIssues, i => i.RuleId == "CR097");
        }
    }
}
