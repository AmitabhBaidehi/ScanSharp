using Microsoft.CodeAnalysis.CSharp;
using ScanSharp.Core.Models;
using ScanSharp.Core.Rules.Performance;
using ScanSharp.Core.Rules.Security;
using ScanSharp.Core.Rules.SharePoint;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Rules
{
    public class PhaseG1RuleTests
    {
        [Fact]
        public void CR099_InsecureDeserialization_PositiveAndNegative()
        {
            var rule = new InsecureDeserializationRule();

            // Violation 1: BinaryFormatter instantiation
            string badCode1 = @"
                using System.Runtime.Serialization.Formatters.Binary;
                public class Demo {
                    public void Process(byte[] data) {
                        var formatter = new BinaryFormatter();
                    }
                }";

            var tree1 = CSharpSyntaxTree.ParseText(badCode1);
            var ctx1 = new FileContext { FilePath = "test1.cs", FileType = "cs", SyntaxTree = tree1 };
            var issues1 = rule.Analyze(ctx1);
            Assert.Single(issues1);
            Assert.Equal("CR099", issues1[0].RuleId);

            // Violation 2: Newtonsoft.Json TypeNameHandling.All
            string badCode2 = @"
                using Newtonsoft.Json;
                public class Demo {
                    public void Configure() {
                        var settings = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.All };
                    }
                }";

            var tree2 = CSharpSyntaxTree.ParseText(badCode2);
            var ctx2 = new FileContext { FilePath = "test2.cs", FileType = "cs", SyntaxTree = tree2 };
            var issues2 = rule.Analyze(ctx2);
            Assert.Single(issues2);
            Assert.Equal("CR099", issues2[0].RuleId);

            // Clean Code: Safe System.Text.Json / TypeNameHandling.None
            string cleanCode = @"
                using System.Text.Json;
                public class Demo {
                    public void Process(string json) {
                        var obj = JsonSerializer.Deserialize<Demo>(json);
                    }
                }";

            var cleanTree = CSharpSyntaxTree.ParseText(cleanCode);
            var cleanCtx = new FileContext { FilePath = "clean.cs", FileType = "cs", SyntaxTree = cleanTree };
            var cleanIssues = rule.Analyze(cleanCtx);
            Assert.Empty(cleanIssues);
        }

        [Fact]
        public void CR100_ViewStateProtection_PositiveAndNegative()
        {
            var rule = new ViewStateProtectionRule();

            // Violation: enableViewStateMac="false" in ASPX/Config
            string badAspx = @"<%@ Page Language=""C#"" AutoEventWireup=""true"" EnableViewStateMac=""false"" %>";
            var ctx1 = new FileContext { FilePath = "Test.aspx", FileType = "aspx", RawContent = badAspx };
            var issues1 = rule.Analyze(ctx1);
            Assert.Single(issues1);
            Assert.Equal("CR100", issues1[0].RuleId);

            // Clean ASPX
            string cleanAspx = @"<%@ Page Language=""C#"" AutoEventWireup=""true"" EnableViewStateMac=""true"" %>";
            var cleanCtx = new FileContext { FilePath = "Clean.aspx", FileType = "aspx", RawContent = cleanAspx };
            var cleanIssues = rule.Analyze(cleanCtx);
            Assert.Empty(cleanIssues);
        }

        [Fact]
        public void CR101_CamlInjection_PositiveAndNegative()
        {
            var rule = new CamlInjectionRule();

            // Violation: String concatenation inside CAML query
            string badCode = @"
                public class Demo {
                    public void Search(string input) {
                        var query = new SPQuery();
                        query.Query = ""<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>"" + input + ""</Value></Eq></Where>"";
                    }
                }";

            var tree = CSharpSyntaxTree.ParseText(badCode);
            var ctx = new FileContext { FilePath = "test.cs", FileType = "cs", SyntaxTree = tree };
            var issues = rule.Analyze(ctx);
            Assert.Single(issues);
            Assert.Equal("CR101", issues[0].RuleId);

            // Clean Code: Safe query assignment
            string cleanCode = @"
                public class Demo {
                    public void Search(string safeVal) {
                        var query = new SPQuery();
                        query.Query = ""<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>StaticTitle</Value></Eq></Where>"";
                    }
                }";

            var cleanTree = CSharpSyntaxTree.ParseText(cleanCode);
            var cleanCtx = new FileContext { FilePath = "clean.cs", FileType = "cs", SyntaxTree = cleanTree };
            var cleanIssues = rule.Analyze(cleanCtx);
            Assert.Empty(cleanIssues);
        }

        [Fact]
        public void CR102_UnboundedSpQuery_PositiveAndNegative()
        {
            var rule = new UnboundedSpQueryRule();

            // Violation: SPQuery created without RowLimit assignment
            string badCode = @"
                public class Demo {
                    public void FetchData() {
                        var q = new SPQuery();
                        q.Query = ""<Where></Where>"";
                    }
                }";

            var tree = CSharpSyntaxTree.ParseText(badCode);
            var ctx = new FileContext { FilePath = "test.cs", FileType = "cs", SyntaxTree = tree };
            var issues = rule.Analyze(ctx);
            Assert.Single(issues);
            Assert.Equal("CR102", issues[0].RuleId);

            // Clean Code: SPQuery with RowLimit explicitly set
            string cleanCode = @"
                public class Demo {
                    public void FetchData() {
                        var q = new SPQuery();
                        q.RowLimit = 50;
                        q.Query = ""<Where></Where>"";
                    }
                }";

            var cleanTree = CSharpSyntaxTree.ParseText(cleanCode);
            var cleanCtx = new FileContext { FilePath = "clean.cs", FileType = "cs", SyntaxTree = cleanTree };
            var cleanIssues = rule.Analyze(cleanCtx);
            Assert.Empty(cleanIssues);
        }

        [Fact]
        public void CR103_HttpClientInstantiation_PositiveAndNegative()
        {
            var rule = new HttpClientInstantiationRule();

            // Violation: new HttpClient() in method body / using block
            string badCode = @"
                using System.Net.Http;
                public class Demo {
                    public async void CallApi() {
                        using (var client = new HttpClient()) {
                            var resp = await client.GetAsync(""http://test.com"");
                        }
                    }
                }";

            var tree = CSharpSyntaxTree.ParseText(badCode);
            var ctx = new FileContext { FilePath = "test.cs", FileType = "cs", SyntaxTree = tree };
            var issues = rule.Analyze(ctx);
            Assert.Single(issues);
            Assert.Equal("CR103", issues[0].RuleId);

            // Clean Code: Class field reuse / IHttpClientFactory
            string cleanCode = @"
                using System.Net.Http;
                public class Demo {
                    private static readonly HttpClient _client = new HttpClient();
                    public async void CallApi() {
                        var resp = await _client.GetAsync(""http://test.com"");
                    }
                }";

            var cleanTree = CSharpSyntaxTree.ParseText(cleanCode);
            var cleanCtx = new FileContext { FilePath = "clean.cs", FileType = "cs", SyntaxTree = cleanTree };
            var cleanIssues = rule.Analyze(cleanCtx);
            Assert.Empty(cleanIssues);
        }
    }
}
