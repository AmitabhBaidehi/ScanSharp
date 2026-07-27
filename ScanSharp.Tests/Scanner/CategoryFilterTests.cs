using Xunit;
using ScanSharp.Core.SqlRules;
using ScanSharp.Core.Models;
using Microsoft.SqlServer.TransactSql.ScriptDom;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Tests.Scanner
{
    public class CategoryFilterTests
    {
        [Fact]
        public void SqlRuleEngine_AnalyzeSql_FiltersBySelectedCategories()
        {
            var engine = new SqlRuleEngine();
            var parser = new TSql150Parser(false);
            string badSql = "SELECT * FROM Users; DECLARE @cur CURSOR;";

            // Test 1: Only "Performance" category (should trigger SR001 SELECT * & SR003 CURSOR)
            var performanceCategories = new HashSet<string> { "Performance" };
            var perfIssues = engine.AnalyzeSql(badSql, "dbo.TestProc", parser, null, performanceCategories);

            Assert.All(perfIssues, i => Assert.Equal("Performance", engine.Rules.First(r => r.RuleId == i.RuleId).Category));

            // Test 2: Only "SQL Safety" category
            var safetyCategories = new HashSet<string> { "SQL Safety" };
            var safetyIssues = engine.AnalyzeSql(badSql, "dbo.TestProc", parser, null, safetyCategories);

            Assert.All(safetyIssues, i => Assert.Equal("SQL Safety", engine.Rules.First(r => r.RuleId == i.RuleId).Category));
        }
    }
}
