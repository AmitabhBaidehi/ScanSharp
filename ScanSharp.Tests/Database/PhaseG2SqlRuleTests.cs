using Microsoft.SqlServer.TransactSql.ScriptDom;
using ScanSharp.Core.Models;
using ScanSharp.Core.Models.Database;
using ScanSharp.Core.SqlRules.Rules;
using System.Collections.Generic;
using System.IO;

namespace ScanSharp.Tests.Database
{
    public class PhaseG2SqlRuleTests
    {
        private TSqlFragment ParseSql(string sql)
        {
            var parser = new TSql150Parser(false);
            return parser.Parse(new StringReader(sql), out _);
        }

        [Xunit.Fact]
        public void SR010_UpdateDeleteWithoutWhere_PositiveAndNegative()
        {
            var rule = new UpdateDeleteWithoutWhereRule();

            // Violation: UPDATE without WHERE
            string badSql = "CREATE PROCEDURE dbo.PurgeData AS BEGIN UPDATE Customers SET Status = 'Inactive'; END;";
            var fragment1 = ParseSql(badSql);
            var issues1 = rule.Analyze(fragment1, badSql, "dbo.PurgeData");
            Xunit.Assert.Single(issues1);
            Xunit.Assert.Equal("SR010", issues1[0].RuleId);

            // Clean SQL: UPDATE WITH WHERE & TRUNCATE TABLE (should NOT trigger)
            string cleanSql = "CREATE PROCEDURE dbo.PurgeData AS BEGIN UPDATE Customers SET Status = 'Inactive' WHERE CustomerID = 1; TRUNCATE TABLE AuditLog; END;";
            var cleanFragment = ParseSql(cleanSql);
            var cleanIssues = rule.Analyze(cleanFragment, cleanSql, "dbo.PurgeData");
            Xunit.Assert.Empty(cleanIssues);
        }

        [Xunit.Fact]
        public void SR011_WildcardLeadingLike_PositiveAndNegative()
        {
            var rule = new WildcardLeadingLikeRule();

            // Violation: Leading wildcard %
            string badSql = "CREATE PROCEDURE dbo.SearchCustomer AS BEGIN SELECT * FROM Customers WHERE CustomerName LIKE '%Smith%'; END;";
            var fragment1 = ParseSql(badSql);
            var issues1 = rule.Analyze(fragment1, badSql, "dbo.SearchCustomer");
            Xunit.Assert.Single(issues1);
            Xunit.Assert.Equal("SR011", issues1[0].RuleId);

            // Clean SQL: Trailing wildcard only (index seek friendly)
            string cleanSql = "CREATE PROCEDURE dbo.SearchCustomer AS BEGIN SELECT CustomerID FROM Customers WHERE CustomerName LIKE 'Smith%'; END;";
            var cleanFragment = ParseSql(cleanSql);
            var cleanIssues = rule.Analyze(cleanFragment, cleanSql, "dbo.SearchCustomer");
            Xunit.Assert.Empty(cleanIssues);
        }

        [Xunit.Fact]
        public void SR012_ImplicitColumnTypeConversion_PositiveAndNegative()
        {
            var rule = new ImplicitColumnTypeConversionRule();

            var dbModel = new DatabaseModel
            {
                Tables = new List<TableMetadata>
                {
                    new TableMetadata
                    {
                        TableName = "Customers",
                        Columns = new List<ColumnMetadata>
                        {
                            new ColumnMetadata { ColumnName = "NationalID", DataType = "NVARCHAR" },
                            new ColumnMetadata { ColumnName = "Age", DataType = "INT" }
                        }
                    }
                }
            };

            // Violation: Non-Unicode string '123' compared against NVARCHAR column
            string badSql = "CREATE PROCEDURE dbo.GetCust AS BEGIN SELECT * FROM Customers WHERE NationalID = '12345'; END;";
            var fragment1 = ParseSql(badSql);
            var issues1 = rule.Analyze(fragment1, badSql, "dbo.GetCust", dbModel);
            Xunit.Assert.Single(issues1);
            Xunit.Assert.Equal("SR012", issues1[0].RuleId);

            // Clean SQL: Unicode string N'12345' matching NVARCHAR column
            string cleanSql = "CREATE PROCEDURE dbo.GetCust AS BEGIN SELECT * FROM Customers WHERE NationalID = N'12345'; END;";
            var cleanFragment = ParseSql(cleanSql);
            var cleanIssues = rule.Analyze(cleanFragment, cleanSql, "dbo.GetCust", dbModel);
            Xunit.Assert.Empty(cleanIssues);
        }

        [Xunit.Fact]
        public void SR013_DangerousExtendedProcedures_PositiveAndNegative()
        {
            var rule = new DangerousExtendedProceduresRule();

            // Violation: xp_cmdshell call
            string badSql = "CREATE PROCEDURE dbo.RunShell AS BEGIN EXEC xp_cmdshell 'dir'; END;";
            var fragment1 = ParseSql(badSql);
            var issues1 = rule.Analyze(fragment1, badSql, "dbo.RunShell");
            Xunit.Assert.Single(issues1);
            Xunit.Assert.Equal("SR013", issues1[0].RuleId);

            // Clean SQL: Safe standard stored procedure call
            string cleanSql = "CREATE PROCEDURE dbo.SafeProc AS BEGIN EXEC dbo.CalculateTax; END;";
            var cleanFragment = ParseSql(cleanSql);
            var cleanIssues = rule.Analyze(cleanFragment, cleanSql, "dbo.SafeProc");
            Xunit.Assert.Empty(cleanIssues);
        }
    }
}
