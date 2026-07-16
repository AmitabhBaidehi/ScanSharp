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
    /// Verification suite for expanded static security analysis rules.
    /// </summary>
    public class SecurityRulesExpansionTests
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

        private FileContext BuildGenericContext(string code, string fileType, string fileName)
        {
            var lines = code.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            return new FileContext
            {
                FilePath      = @"C:\Test\" + fileName,
                FileName      = fileName,
                ProjectName   = "TestProject",
                FileType      = fileType,
                RawContent    = code,
                Lines         = lines,
                SyntaxTree    = null,
                SemanticModel = null
            };
        }

        // --- SQL Injection (Format & StringBuilder) ---

        [Fact]
        public void SqlInjectionRule_Detects_StringFormat()
        {
            var rule = new SqlInjectionRule();
            var code = @"
public class Repo
{
    public void Get(string id)
    {
        var sql = string.Format(""SELECT * FROM Users WHERE Id = {0}"", id);
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("string.Format"));
        }

        [Fact]
        public void SqlInjectionRule_Detects_StringBuilderAppend()
        {
            var rule = new SqlInjectionRule();
            var code = @"
public class Repo
{
    public void Get(string id)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(""SELECT * FROM Users WHERE Id = "" + id);
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("StringBuilder"));
        }

        // --- XssPreventionRule (Control.Text, Aspx, Js) ---

        [Fact]
        public void XssPreventionRule_Detects_ControlText_DirectInput()
        {
            var rule = new XssPreventionRule();
            var code = @"
public class MyPage : System.Web.UI.Page
{
    protected void Page_Load()
    {
        myLabel.Text = Request.QueryString[""input""];
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("Control Text"));
        }

        [Fact]
        public void XssPreventionRule_Detects_UnencodedAspx()
        {
            var rule = new XssPreventionRule();
            var code = @"<%= Request.QueryString[""userInput""] %>";
            var context = BuildGenericContext(code, FileTypeTokens.Aspx, "test.aspx");
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("Unencoded ASPX"));
        }

        [Fact]
        public void XssPreventionRule_Detects_JsInnerHTML()
        {
            var rule = new XssPreventionRule();
            var code = @"element.innerHTML = variableContent;";
            var context = BuildGenericContext(code, FileTypeTokens.Js, "test.js");
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("innerHTML"));
        }

        // --- HardcodedCredentialsRule (Secrets, API keys, IVs) ---

        [Fact]
        public void HardcodedCredentialsRule_Detects_ApiKey()
        {
            var rule = new HardcodedCredentialsRule();
            var code = @"var myApiKey = ""AIzaSyD-1234567890abcdefghijkl"";";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("API key"));
        }

        [Fact]
        public void HardcodedCredentialsRule_Detects_StaticIv()
        {
            var rule = new HardcodedCredentialsRule();
            var code = @"var encryptionIv = ""1234567890123456"";";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("API key"));
        }

        // --- InsecureCryptographyRule ---

        [Fact]
        public void InsecureCryptographyRule_Detects_MD5()
        {
            var rule = new InsecureCryptographyRule();
            var code = @"
using System.Security.Cryptography;
public class Crypto
{
    public void Run()
    {
        var provider = new MD5CryptoServiceProvider();
        var sha = SHA1.Create();
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("MD5"));
            Assert.Contains(issues, i => i.Description.Contains("SHA1"));
        }

        [Fact]
        public void InsecureCryptographyRule_Detects_InsecureRandom()
        {
            var rule = new InsecureCryptographyRule();
            var code = @"
public class Crypto
{
    public void Run()
    {
        var passwordSalt = new System.Random();
    }
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("System.Random"));
        }

        [Fact]
        public void InsecureCryptographyRule_Detects_HardcodedIvSalt()
        {
            var rule = new InsecureCryptographyRule();
            var code = @"
public class Crypto
{
    private byte[] iv = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
    private string salt = ""固定ソルト"";
}";
            var context = BuildCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.Description.Contains("IV or salt"));
        }
    }
}
