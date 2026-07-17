using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using ScanSharp.Core.SqlRules;
using ScanSharp.Core.SqlRules.Rules;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Database
{
    /// <summary>
    /// Verification suite for individual static analysis T-SQL rules.
    /// </summary>
    public class SqlRulesTests
    {
        private static TSqlFragment ParseSql(string sql)
        {
            var parser = new TSql160Parser(true);
            IList<ParseError> errors;
            using (var reader = new StringReader(sql))
            {
                var fragment = parser.Parse(reader, out errors);
                Assert.Empty(errors);
                return fragment;
            }
        }

        [Fact]
        public void SelectStarRule_FlagsSelectStarAndAllowsSpecificColumns()
        {
            var rule = new SelectStarRule();

            var badSql = "CREATE PROCEDURE TestProc AS BEGIN SELECT * FROM Users; END";
            var goodSql = "CREATE PROCEDURE TestProc AS BEGIN SELECT ID, Name FROM Users; END";

            var badIssues = rule.Analyze(ParseSql(badSql), badSql, "dbo.TestProc");
            var goodIssues = rule.Analyze(ParseSql(goodSql), goodSql, "dbo.TestProc");

            Assert.Single(badIssues);
            Assert.Equal("SR001", badIssues[0].RuleId);
            Assert.Empty(goodIssues);
        }

        [Fact]
        public void MissingErrorHandlingRule_FlagsUnprotectedModifications()
        {
            var rule = new MissingErrorHandlingRule();

            var badSql = @"
                CREATE PROCEDURE TestProc AS 
                BEGIN 
                    INSERT INTO Users (ID, Name) VALUES (1, 'A'); 
                END";

            var goodSql = @"
                CREATE PROCEDURE TestProc AS 
                BEGIN 
                    BEGIN TRY
                        INSERT INTO Users (ID, Name) VALUES (1, 'A'); 
                    END TRY
                    BEGIN CATCH
                        PRINT 'Error';
                    END CATCH
                END";

            var badIssues = rule.Analyze(ParseSql(badSql), badSql, "dbo.TestProc");
            var goodIssues = rule.Analyze(ParseSql(goodSql), goodSql, "dbo.TestProc");

            Assert.Single(badIssues);
            Assert.Equal("SR002", badIssues[0].RuleId);
            Assert.Empty(goodIssues);
        }

        [Fact]
        public void CursorUsageRule_FlagsCursors()
        {
            var rule = new CursorUsageRule();

            var badSql = @"
                CREATE PROCEDURE TestProc AS 
                BEGIN 
                    DECLARE test_cursor CURSOR FOR SELECT ID FROM Users;
                    OPEN test_cursor;
                    CLOSE test_cursor;
                    DEALLOCATE test_cursor;
                END";

            var goodSql = @"
                CREATE PROCEDURE TestProc AS 
                BEGIN 
                    SELECT ID FROM Users;
                END";

            var badIssues = rule.Analyze(ParseSql(badSql), badSql, "dbo.TestProc");
            var goodIssues = rule.Analyze(ParseSql(goodSql), goodSql, "dbo.TestProc");

            Assert.Single(badIssues);
            Assert.Equal("SR003", badIssues[0].RuleId);
            Assert.Empty(goodIssues);
        }

        [Fact]
        public void DynamicSqlParameterizationRule_FlagsConcatenationsAndAllowsParameterization()
        {
            var rule = new DynamicSqlParameterizationRule();

            var badSql1 = @"
                CREATE PROCEDURE TestProc @Name VARCHAR(100) AS 
                BEGIN 
                    DECLARE @sql NVARCHAR(MAX) = 'SELECT * FROM Users WHERE Name = ''' + @Name + '''';
                    EXEC(@sql);
                END";

            var badSql2 = @"
                CREATE PROCEDURE TestProc @Name VARCHAR(100) AS 
                BEGIN 
                    DECLARE @sql NVARCHAR(MAX);
                    SET @sql = 'SELECT * FROM Users WHERE Name = ''' + @Name + '''';
                    EXEC sp_executesql @sql;
                END";

            var goodSql = @"
                CREATE PROCEDURE TestProc @Name VARCHAR(100) AS 
                BEGIN 
                    DECLARE @sql NVARCHAR(MAX) = 'SELECT * FROM Users WHERE Name = @NameParam';
                    EXEC sp_executesql @sql, N'@NameParam VARCHAR(100)', @NameParam = @Name;
                END";

            var badIssues1 = rule.Analyze(ParseSql(badSql1), badSql1, "dbo.TestProc");
            var badIssues2 = rule.Analyze(ParseSql(badSql2), badSql2, "dbo.TestProc");
            var goodIssues = rule.Analyze(ParseSql(goodSql), goodSql, "dbo.TestProc");

            Assert.Single(badIssues1);
            Assert.Equal("SR004", badIssues1[0].RuleId);

            Assert.Single(badIssues2);
            Assert.Equal("SR004", badIssues2[0].RuleId);

            Assert.Empty(goodIssues);
        }
    }
}
