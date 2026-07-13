using ScanSharp.Core.Models;
using ScanSharp.Core.Rules.Security;
using ScanSharp.Core.Scanner;
using System;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Rules
{
    /// <summary>
    /// Tests for CR025 — HardcodedCredentialsRule.
    /// Verifies detection of hardcoded passwords in C# and config files.
    /// </summary>
    public class HardcodedCredentialsRuleTests
    {
        private readonly HardcodedCredentialsRule _rule = new HardcodedCredentialsRule();

        private FileContext BuildTextContext(string content, string fileType, string fileName)
        {
            var lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            return new FileContext
            {
                FilePath    = @"C:\Test\" + fileName,
                FileName    = fileName,
                ProjectName = "TestProject",
                FileType    = fileType,
                RawContent  = content,
                Lines       = lines,
                SyntaxTree  = null,
                SemanticModel = null
            };
        }

        [Fact]
        public void Detects_HardcodedPassword_InCSharp()
        {
            var code = @"
public class Config
{
    private string connStr = ""Server=db;Database=app;User=admin;Password=SecretPass123"";
}";
            var context = BuildTextContext(code, FileTypeTokens.CSharp, "Config.cs");
            var issues = _rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.All(issues, i => Assert.Equal("CR025", i.RuleId));
            Assert.All(issues, i => Assert.Equal(Severity.Critical, i.Severity));
        }

        [Fact]
        public void Detects_HardcodedPassword_InConfig()
        {
            var configContent = @"
<configuration>
  <connectionStrings>
    <add name=""DB"" connectionString=""Server=prod;Database=app;User=sa;password=P@ssw0rd"" />
  </connectionStrings>
</configuration>";
            var context = BuildTextContext(configContent, FileTypeTokens.Config, "web.config");
            var issues = _rule.Analyze(context);

            Assert.NotEmpty(issues);
        }

        [Fact]
        public void NoIssues_WhenNoCredentials()
        {
            var code = @"
public class SafeConfig
{
    private string connStr = ""Server=db;Database=app;Integrated Security=true"";
}";
            var context = BuildTextContext(code, FileTypeTokens.CSharp, "SafeConfig.cs");
            var issues = _rule.Analyze(context);

            Assert.Empty(issues);
        }

        [Fact]
        public void AppliesTo_CSharp_And_Config()
        {
            Assert.True(_rule.AppliesTo(FileTypeTokens.CSharp));
            Assert.True(_rule.AppliesTo(FileTypeTokens.Config));
            Assert.False(_rule.AppliesTo(FileTypeTokens.Js));
            Assert.False(_rule.AppliesTo(FileTypeTokens.Css));
        }

        [Theory]
        [InlineData("password=mySecret123")]
        [InlineData("pwd=MySuperPassword")]
        [InlineData("Password = \"TopSecret\"")]
        public void Detects_VariousPasswordFormats(string passwordLine)
        {
            var code = $"public class X {{ string s = \"{passwordLine}\"; }}";
            var context = BuildTextContext(code, FileTypeTokens.CSharp, "X.cs");
            var issues = _rule.Analyze(context);

            Assert.NotEmpty(issues);
        }

        [Fact]
        public void IssueContains_CorrectMetadata()
        {
            var code = @"var conn = ""password=mySecret"";";
            var context = BuildTextContext(code, FileTypeTokens.CSharp, "Metadata.cs");
            var issues = _rule.Analyze(context);

            Assert.NotEmpty(issues);
            var issue = issues.First();
            Assert.Equal("CR025", issue.RuleId);
            Assert.Equal("Metadata.cs", issue.FileName);
            Assert.Equal("TestProject", issue.ProjectName);
            Assert.Equal(1, issue.LineNumber);
        }
    }
}
