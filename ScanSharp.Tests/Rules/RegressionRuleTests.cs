using Xunit;
using ScanSharp.Core.Rules;
using ScanSharp.Core.Models;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Tests.Rules
{
    public class RegressionRuleTests
    {
        [Fact]
        public void CR074_InsecureHashing_ShouldDetectMD5()
        {
            // Arrange
            var rule = new GenericRegexRule();
            rule.SetId("CR074");
            rule.Pattern = "MD5\\.Create\\(\\)";
            rule.DefaultSeverity = Severity.High;
            rule.Message = "Insecure hashing";
            var context = new FileContext {
                FileName = "test.cs",
                FileType = "cs",
                RawContent = "var md5 = MD5.Create();",
                Lines = new[] { "var md5 = MD5.Create();" }
            };

            // Act
            var issues = rule.Analyze(context);

            // Assert
            Assert.Single(issues);
            Assert.Equal(Severity.High, issues[0].Severity);
        }
    }
}
