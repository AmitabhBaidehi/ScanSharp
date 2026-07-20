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

        [Fact]
        public void ExcessivePermissionsRule_FlagsExecuteAs()
        {
            var rule = new ExcessivePermissionsRule();
            var badSql = "CREATE PROCEDURE TestProc WITH EXECUTE AS OWNER AS BEGIN SELECT 1; END";
            var goodSql = "CREATE PROCEDURE TestProc AS BEGIN SELECT 1; END";

            var badIssues = rule.Analyze(ParseSql(badSql), badSql, "dbo.TestProc");
            var goodIssues = rule.Analyze(ParseSql(goodSql), goodSql, "dbo.TestProc");

            Assert.Single(badIssues);
            Assert.Equal("SR005", badIssues[0].RuleId);
            Assert.Empty(goodIssues);
        }

        [Fact]
        public void MissingInputValidationRule_FlagsUnvalidatedParameters()
        {
            var rule = new MissingInputValidationRule();
            var badSql = @"
                CREATE PROCEDURE TestProc @Param VARCHAR(100) AS 
                BEGIN 
                    SELECT * FROM Users WHERE Name LIKE '%' + @Param + '%';
                END";

            var goodSql = @"
                CREATE PROCEDURE TestProc @Param VARCHAR(100) AS 
                BEGIN 
                    IF @Param IS NULL OR LEN(@Param) > 50
                        THROW 50000, 'Invalid parameter', 1;
                    SELECT * FROM Users WHERE Name LIKE '%' + @Param + '%';
                END";

            var badIssues = rule.Analyze(ParseSql(badSql), badSql, "dbo.TestProc");
            var goodIssues = rule.Analyze(ParseSql(goodSql), goodSql, "dbo.TestProc");

            Assert.Single(badIssues);
            Assert.Equal("SR006", badIssues[0].RuleId);
            Assert.Empty(goodIssues);
        }

        [Fact]
        public void ScalarUdfInJoinOrWhereRule_FlagsUdfCalls()
        {
            var rule = new ScalarUdfInJoinOrWhereRule();
            var badSql = "CREATE PROCEDURE TestProc AS BEGIN SELECT * FROM Users WHERE dbo.CalculateAge(BirthDate) > 18; END";
            var goodSql = "CREATE PROCEDURE TestProc AS BEGIN SELECT * FROM Users WHERE BirthDate < '2008-01-01'; END";

            var badIssues = rule.Analyze(ParseSql(badSql), badSql, "dbo.TestProc");
            var goodIssues = rule.Analyze(ParseSql(goodSql), goodSql, "dbo.TestProc");

            Assert.Single(badIssues);
            Assert.Equal("SR007", badIssues[0].RuleId);
            Assert.Empty(goodIssues);
        }

        [Fact]
        public void MissingSetNoCountOnRule_FlagsMultipleModificationsWithoutSetNoCount()
        {
            var rule = new MissingSetNoCountOnRule();
            var badSql = @"
                CREATE PROCEDURE TestProc AS 
                BEGIN 
                    INSERT INTO Users (ID, Name) VALUES (1, 'A'); 
                    UPDATE Users SET Name = 'B' WHERE ID = 1;
                END";

            var goodSql = @"
                CREATE PROCEDURE TestProc AS 
                BEGIN 
                    SET NOCOUNT ON;
                    INSERT INTO Users (ID, Name) VALUES (1, 'A'); 
                    UPDATE Users SET Name = 'B' WHERE ID = 1;
                END";

            var badIssues = rule.Analyze(ParseSql(badSql), badSql, "dbo.TestProc");
            var goodIssues = rule.Analyze(ParseSql(goodSql), goodSql, "dbo.TestProc");

            Assert.Single(badIssues);
            Assert.Equal("SR008", badIssues[0].RuleId);
            Assert.Empty(goodIssues);
        }

        [Fact]
        public void MissingIndexOnFilterColumnRule_HeuristicAndPreciseCheck()
        {
            var rule = new MissingIndexOnFilterColumnRule();
            var sql = "CREATE PROCEDURE TestProc AS BEGIN SELECT * FROM Users WHERE Status = 'Active'; END";

            // Heuristic (dbModel = null) should flag 'Status'
            var heuristicIssues = rule.Analyze(ParseSql(sql), sql, "dbo.TestProc", null);
            Assert.Single(heuristicIssues);
            Assert.Equal("SR009", heuristicIssues[0].RuleId);

            // Precise Check: table exists, column not indexed -> flags it
            var dbModel = new ScanSharp.Core.Models.Database.DatabaseModel();
            var table = new ScanSharp.Core.Models.Database.TableMetadata { SchemaName = "dbo", TableName = "Users" };
            table.Columns.Add(new ScanSharp.Core.Models.Database.ColumnMetadata { ColumnName = "Status", DataType = "varchar", IsPrimaryKey = false, IsForeignKey = false });
            dbModel.Tables.Add(table);

            var preciseBadIssues = rule.Analyze(ParseSql(sql), sql, "dbo.TestProc", dbModel);
            Assert.Single(preciseBadIssues);

            // Precise Check: column indexed -> no violation
            table.IndexedColumns.Add("Status");
            var preciseGoodIssues = rule.Analyze(ParseSql(sql), sql, "dbo.TestProc", dbModel);
            Assert.Empty(preciseGoodIssues);
        }
    }
}
