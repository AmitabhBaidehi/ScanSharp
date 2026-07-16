using ScanSharp.Core.Database;
using ScanSharp.Core.Models.Database;
using System;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Database
{
    /// <summary>
    /// Verification suite for Database Connection Profile storage, DPAPI encryption, and metadata catalog retrieval.
    /// </summary>
    public class DatabaseServiceTests
    {
        private const string LocalConnectionString = "Server=localhost;Integrated Security=True;Connect Timeout=5;";

        /// <summary>
        /// Verifies that passwords encrypted with DPAPI can be decrypted back to their original value.
        /// </summary>
        [Fact]
        public void ConnectionProfileService_EncryptsAndDecryptsPasswords()
        {
            var service = new ConnectionProfileService();
            var originalPassword = "SuperSecretPassword123!";

            var encrypted = service.EncryptPassword(originalPassword);
            Assert.NotEmpty(encrypted);
            Assert.NotEqual(originalPassword, encrypted);

            var decrypted = service.DecryptPassword(encrypted);
            Assert.Equal(originalPassword, decrypted);
        }

        /// <summary>
        /// Verifies that Connection profiles can be successfully saved, loaded, and deleted.
        /// </summary>
        [Fact]
        public void ConnectionProfileService_SavesLoadsAndDeletesProfiles()
        {
            var service = new ConnectionProfileService();
            var profileName = "TestTempProfile_" + Guid.NewGuid().ToString();

            var profile = new DatabaseProfile
            {
                ProfileName = profileName,
                Server = "localhost\\SQLEXPRESS",
                UseWindowsAuth = false,
                Username = "sa",
                EncryptedPassword = service.EncryptPassword("password123"),
                CreatedDate = DateTime.Now
            };

            // Save
            service.SaveProfile(profile);

            // Load All
            var all = service.LoadAllProfiles();
            var loaded = all.FirstOrDefault(p => p.ProfileName == profileName);

            Assert.NotNull(loaded);
            Assert.Equal(profile.Server, loaded.Server);
            Assert.Equal(profile.UseWindowsAuth, loaded.UseWindowsAuth);
            Assert.Equal(profile.Username, loaded.Username);
            Assert.Equal("password123", service.DecryptPassword(loaded.EncryptedPassword));

            // Delete
            service.DeleteProfile(profileName);

            // Load All again
            all = service.LoadAllProfiles();
            loaded = all.FirstOrDefault(p => p.ProfileName == profileName);
            Assert.Null(loaded);
        }

        /// <summary>
        /// Integration test that sets up a local test database, queries its metadata via SqlConnectionService,
        /// and verifies all tables, columns, routines, and parameters are correctly identified.
        /// </summary>
        [Fact]
        public void SqlConnectionService_Integration_VerifyMetadataExtraction()
        {
            // First check if a local SQL server is running and reachable
            try
            {
                using (var conn = new SqlConnection(LocalConnectionString))
                {
                    conn.Open();
                }
            }
            catch
            {
                // SQL Server not available in this test runner context; skip integration test
                return;
            }

            // Setup the test database schema
            SetupTestDatabase();

            var service = new SqlConnectionService();
            var dbConnStr = service.GetConnectionString("localhost", true, "", "", "ScanSharpTestDb", 5);

            // 1. Test version retrieval
            var version = service.TestConnectionAndGetVersion(dbConnStr);
            Assert.NotEmpty(version);

            // 2. Test database listing
            var dbs = service.ListDatabases(dbConnStr);
            Assert.Contains("ScanSharpTestDb", dbs);

            // 3. Test schema loading
            var schema = service.LoadSchema(dbConnStr, "ScanSharpTestDb");
            Assert.NotNull(schema);
            Assert.Equal("ScanSharpTestDb", schema.DatabaseName);
            Assert.Equal(version, schema.ServerVersion);

            // Assert Tables
            var customers = schema.Tables.FirstOrDefault(t => t.TableName == "Customers");
            Assert.NotNull(customers);
            var custIdCol = customers.Columns.FirstOrDefault(c => c.ColumnName == "CustomerID");
            Assert.NotNull(custIdCol);
            Assert.True(custIdCol.IsPrimaryKey);
            Assert.False(custIdCol.IsNullable);

            var orders = schema.Tables.FirstOrDefault(t => t.TableName == "Orders");
            Assert.NotNull(orders);
            var orderCustIdCol = orders.Columns.FirstOrDefault(c => c.ColumnName == "CustomerID");
            Assert.NotNull(orderCustIdCol);
            Assert.True(orderCustIdCol.IsForeignKey);

            // Assert Foreign Keys
            var fk = schema.ForeignKeys.FirstOrDefault(f => f.ConstraintName == "FK_Orders_Customers");
            Assert.NotNull(fk);
            Assert.Equal("Orders", fk.ParentTable);
            Assert.Equal("CustomerID", fk.ParentColumn);
            Assert.Equal("Customers", fk.ReferencedTable);
            Assert.Equal("CustomerID", fk.ReferencedColumn);

            // Assert Routines
            var getOrdersProc = schema.Objects.FirstOrDefault(o => o.ObjectName == "GetCustomerOrders");
            Assert.NotNull(getOrdersProc);
            Assert.Equal("PROCEDURE", getOrdersProc.ObjectType);
            Assert.False(getOrdersProc.IsEncrypted);
            Assert.Contains("@CustId int", getOrdersProc.Parameters);
            Assert.Contains("@MinDate datetime", getOrdersProc.Parameters);

            var secureProc = schema.Objects.FirstOrDefault(o => o.ObjectName == "SecureProcedure");
            Assert.NotNull(secureProc);
            Assert.Equal("PROCEDURE", secureProc.ObjectType);
            Assert.True(secureProc.IsEncrypted); // Successfully verified WITH ENCRYPTION flag!

            var discountFunc = schema.Objects.FirstOrDefault(o => o.ObjectName == "CalculateDiscount");
            Assert.NotNull(discountFunc);
            Assert.Equal("FUNCTION", discountFunc.ObjectType);
            Assert.False(discountFunc.IsEncrypted);
            Assert.Contains("@TotalAmount decimal", discountFunc.Parameters);
        }

        private void SetupTestDatabase()
        {
            using (var masterConn = new SqlConnection(LocalConnectionString))
            {
                masterConn.Open();
                
                // Create database if not exists
                var createDbSql = @"
                    IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = 'ScanSharpTestDb')
                    BEGIN
                        CREATE DATABASE ScanSharpTestDb;
                    END";
                using (var cmd = new SqlCommand(createDbSql, masterConn))
                {
                    cmd.ExecuteNonQuery();
                }
            }

            var dbConnStr = "Server=localhost;Database=ScanSharpTestDb;Integrated Security=True;Connect Timeout=5;";
            using (var dbConn = new SqlConnection(dbConnStr))
            {
                dbConn.Open();

                // Create Customers table
                var table1Sql = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Customers')
                    BEGIN
                        CREATE TABLE Customers (
                            CustomerID INT PRIMARY KEY,
                            CustomerName VARCHAR(100) NOT NULL,
                            Email VARCHAR(100) NULL
                        );
                    END";
                using (var cmd = new SqlCommand(table1Sql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Create Orders table with FK
                var table2Sql = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Orders')
                    BEGIN
                        CREATE TABLE Orders (
                            OrderID INT PRIMARY KEY,
                            CustomerID INT NOT NULL,
                            OrderDate DATETIME NOT NULL,
                            CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerID) REFERENCES Customers(CustomerID)
                        );
                    END";
                using (var cmd = new SqlCommand(table2Sql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Create plain SP
                var sp1Sql = @"
                    IF NOT EXISTS (SELECT * FROM sys.objects WHERE type = 'P' AND name = 'GetCustomerOrders')
                    BEGIN
                        EXEC('
                        CREATE PROCEDURE GetCustomerOrders
                            @CustId INT,
                            @MinDate DATETIME
                        AS
                        BEGIN
                            SELECT * FROM Orders WHERE CustomerID = @CustId AND OrderDate >= @MinDate;
                        END');
                    END";
                using (var cmd = new SqlCommand(sp1Sql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Create encrypted SP
                var sp2Sql = @"
                    IF NOT EXISTS (SELECT * FROM sys.objects WHERE type = 'P' AND name = 'SecureProcedure')
                    BEGIN
                        EXEC('
                        CREATE PROCEDURE SecureProcedure
                        WITH ENCRYPTION
                        AS
                        BEGIN
                            SELECT 1 AS SecretVal;
                        END');
                    END";
                using (var cmd = new SqlCommand(sp2Sql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                var fnSql = @"
                    IF NOT EXISTS (SELECT * FROM sys.objects WHERE type IN ('FN', 'IF', 'TF') AND name = 'CalculateDiscount')
                    BEGIN
                        EXEC('
                        CREATE FUNCTION CalculateDiscount (
                            @TotalAmount DECIMAL(18,2)
                        )
                        RETURNS DECIMAL(18,2)
                        AS
                        BEGIN
                            RETURN @TotalAmount * 0.10;
                        END');
                    END";
                using (var cmd = new SqlCommand(fnSql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }
            }
        }
    }
}
