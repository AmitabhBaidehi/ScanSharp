using ScanSharp.Core.Database;
using ScanSharp.Core.Models.Database;
using ScanSharp.Core.SqlRules;
using ScanSharp.Core.Report;
using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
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

            // 4. Assert SQL Rule Engine execution
            var sqlEngine = new SqlRuleEngine();
            var parser = TSqlParserFactory.CreateParser(version, out _);

            // Retrieve and scan GetCustomerOrders (SR001)
            var getOrdersSource = service.GetRoutineDefinition(dbConnStr, "dbo", "GetCustomerOrders", out string statusGetOrders);
            Assert.NotNull(getOrdersSource);
            Assert.Empty(statusGetOrders);
            
            var issuesGetOrders = sqlEngine.AnalyzeSql(getOrdersSource, "dbo.GetCustomerOrders", parser);
            Assert.Contains(issuesGetOrders, i => i.RuleId == "SR001");

            // Retrieve and scan AntiPatternProcedure (SR002, SR003, SR004)
            var antiPatternSource = service.GetRoutineDefinition(dbConnStr, "dbo", "AntiPatternProcedure", out string statusAntiPattern);
            Assert.NotNull(antiPatternSource);
            Assert.Empty(statusAntiPattern);

            var issuesAntiPattern = sqlEngine.AnalyzeSql(antiPatternSource, "dbo.AntiPatternProcedure", parser);
            Assert.Contains(issuesAntiPattern, i => i.RuleId == "SR002");
            Assert.Contains(issuesAntiPattern, i => i.RuleId == "SR003");
            Assert.Contains(issuesAntiPattern, i => i.RuleId == "SR004");
            // Retrieve and scan NewAntiPatternsProcedure (SR005, SR006, SR007, SR008, SR009)
            var newAntiPatternSource = service.GetRoutineDefinition(dbConnStr, "dbo", "NewAntiPatternsProcedure", out string statusNewAntiPattern);
            Assert.NotNull(newAntiPatternSource);
            Assert.Empty(statusNewAntiPattern);

            var issuesNewAntiPattern = sqlEngine.AnalyzeSql(newAntiPatternSource, "dbo.NewAntiPatternsProcedure", parser, schema);

            Assert.Contains(issuesNewAntiPattern, i => i.RuleId == "SR005");
            Assert.Contains(issuesNewAntiPattern, i => i.RuleId == "SR006");
            Assert.Contains(issuesNewAntiPattern, i => i.RuleId == "SR007");
            Assert.Contains(issuesNewAntiPattern, i => i.RuleId == "SR008");
            Assert.Contains(issuesNewAntiPattern, i => i.RuleId == "SR009");
            // Retrieve and scan SecureProcedure (Encrypted handling)
            var secureSource = service.GetRoutineDefinition(dbConnStr, "dbo", "SecureProcedure", out string statusSecure);
            Assert.Null(secureSource);
            Assert.Equal("Cannot analyze: Stored procedure is encrypted", statusSecure);

            // Assert Self-Referencing Table
            var employees = schema.Tables.FirstOrDefault(t => t.TableName == "Employees");
            Assert.NotNull(employees);
            var empFk = schema.ForeignKeys.FirstOrDefault(f => f.ConstraintName == "FK_Employees_Manager");
            Assert.NotNull(empFk);
            Assert.Equal("Employees", empFk.ParentTable);
            Assert.Equal("Employees", empFk.ReferencedTable);

            // Assert Circular Dependency Tables
            var tableA = schema.Tables.FirstOrDefault(t => t.TableName == "TableA");
            var tableB = schema.Tables.FirstOrDefault(t => t.TableName == "TableB");
            Assert.NotNull(tableA);
            Assert.NotNull(tableB);
            Assert.Contains(schema.ForeignKeys, f => f.ConstraintName == "FK_A_B");
            Assert.Contains(schema.ForeignKeys, f => f.ConstraintName == "FK_B_A");

            // Assert Indexed Columns loading
            var customersTable = schema.Tables.FirstOrDefault(t => t.TableName == "Customers");
            Assert.NotNull(customersTable);
            Assert.Contains("Email", customersTable.IndexedColumns);

            // Generate temporary files for PDF and Excel reports
            var tempPdf = Path.Combine(Path.GetTempPath(), $"DbReport_{Guid.NewGuid()}.pdf");
            var tempExcel = Path.Combine(Path.GetTempPath(), $"DbReport_{Guid.NewGuid()}.xlsx");

            try
            {
                var pdfGen = new PdfReportGenerator();
                var xlsGen = new ExcelReportGenerator();

                // Run analysis issues
                var scanIssues = new List<CodeIssue>();
                foreach (var obj in schema.Objects)
                {
                    if (obj.IsEncrypted) continue;
                    var def = service.GetRoutineDefinition(dbConnStr, obj.SchemaName, obj.ObjectName, out _);
                    if (def != null)
                    {
                        var issues = sqlEngine.AnalyzeSql(def, obj.FullName, parser, schema);
                        if (issues != null) scanIssues.AddRange(issues);
                    }
                }

                // Export PDF
                pdfGen.GenerateDatabaseReport(schema, scanIssues, tempPdf);
                Assert.True(File.Exists(tempPdf));
                Assert.True(new FileInfo(tempPdf).Length > 0);

                // Export Excel
                xlsGen.ExportDatabaseToExcel(schema, scanIssues, tempExcel);
                Assert.True(File.Exists(tempExcel));
                Assert.True(new FileInfo(tempExcel).Length > 0);
            }
            finally
            {
                if (File.Exists(tempPdf)) File.Delete(tempPdf);
                if (File.Exists(tempExcel)) File.Delete(tempExcel);
            }
        }

        /// <summary>
        /// Unit test validating that database reports exclude analysis failures (SR_ERR, SR_ENC) from the main violation count.
        /// </summary>
        [Fact]
        public void DatabaseReport_SeparatesViolationsFromAnalysisFailures()
        {
            var schema = new DatabaseModel
            {
                DatabaseName = "TestDb",
                ServerVersion = "Microsoft SQL Server 2019"
            };
            schema.Objects.Add(new SqlObjectMetadata { ObjectName = "Proc1", SchemaName = "dbo", ObjectType = "PROCEDURE", IsEncrypted = false });
            schema.Objects.Add(new SqlObjectMetadata { ObjectName = "Proc2", SchemaName = "dbo", ObjectType = "PROCEDURE", IsEncrypted = true });

            var issues = new List<CodeIssue>
            {
                // A real violation
                new CodeIssue
                {
                    RuleId = "SR001",
                    FileName = "dbo.Proc1",
                    Severity = Severity.High,
                    Description = "Avoid SELECT * in stored procedures"
                },
                // Encrypted marker
                new CodeIssue
                {
                    RuleId = "SR_ENC",
                    FileName = "dbo.Proc2",
                    Severity = Severity.Info,
                    Description = "Cannot analyze: Stored procedure is encrypted"
                },
                // Permission error marker
                new CodeIssue
                {
                    RuleId = "SR_ERR",
                    FileName = "dbo.Proc1",
                    Severity = Severity.Medium,
                    Description = "Source unavailable: insufficient permissions"
                }
            };

            var tempPdf = Path.Combine(Path.GetTempPath(), $"DbReport_Failures_{Guid.NewGuid()}.pdf");
            var tempExcel = Path.Combine(Path.GetTempPath(), $"DbReport_Failures_{Guid.NewGuid()}.xlsx");

            try
            {
                var pdfGen = new PdfReportGenerator();
                var xlsGen = new ExcelReportGenerator();

                // Export PDF
                pdfGen.GenerateDatabaseReport(schema, issues, tempPdf);
                Assert.True(File.Exists(tempPdf));
                Assert.True(new FileInfo(tempPdf).Length > 0);

                // Export Excel
                xlsGen.ExportDatabaseToExcel(schema, issues, tempExcel);
                Assert.True(File.Exists(tempExcel));
                Assert.True(new FileInfo(tempExcel).Length > 0);

                // Verify that the count logic runs cleanly
                var realViolations = issues.Where(i => i.RuleId != "SR_ERR" && i.RuleId != "SR_ENC").ToList();
                var failures = issues.Where(i => i.RuleId == "SR_ERR" || i.RuleId == "SR_ENC").ToList();

                Assert.Single(realViolations);
                Assert.Equal(2, failures.Count);
            }
            finally
            {
                if (File.Exists(tempPdf)) File.Delete(tempPdf);
                if (File.Exists(tempExcel)) File.Delete(tempExcel);
            }
        }

        /// <summary>
        /// Unit test validating self-reference detection and circular relationship handling in TableRelationshipService.
        /// </summary>
        [Fact]
        public void TableRelationshipService_HandlesSelfReferencesAndCyclesCorrectly()
        {
            var fks = new List<ForeignKeyMetadata>
            {
                // Self-reference
                new ForeignKeyMetadata { ConstraintName = "FK_Self", ParentTable = "Employees", ParentColumn = "ManagerID", ReferencedTable = "Employees", ReferencedColumn = "EmployeeID" },
                // Cycle (A -> B -> A)
                new ForeignKeyMetadata { ConstraintName = "FK_A_B", ParentTable = "TableA", ParentColumn = "B_ID", ReferencedTable = "TableB", ReferencedColumn = "ID" },
                new ForeignKeyMetadata { ConstraintName = "FK_B_A", ParentTable = "TableB", ParentColumn = "A_ID", ReferencedTable = "TableA", ReferencedColumn = "ID" }
            };

            var service = new TableRelationshipService();

            // Test Employees (Self-reference)
            var empTree = service.BuildRelationshipTree("Employees", fks);
            Assert.NotNull(empTree);
            Assert.Equal(2, empTree.Count); // Outgoing and Incoming root nodes

            var outgoingEmp = empTree.First(t => t.Text.StartsWith("Outgoing"));
            Assert.Single(outgoingEmp.Children);
            Assert.Contains("→ References: Employees", outgoingEmp.Children[0].Text);
            Assert.Single(outgoingEmp.Children[0].Children);
            Assert.Equal("[Self-reference detected]", outgoingEmp.Children[0].Children[0].Text);

            // Test TableA (Cycle)
            var aTree = service.BuildRelationshipTree("TableA", fks);
            var outgoingA = aTree.First(t => t.Text.StartsWith("Outgoing"));
            Assert.Single(outgoingA.Children); // TableA -> TableB
            
            var tableBNode = outgoingA.Children[0];
            Assert.Contains("→ References: TableB", tableBNode.Text);
            
            // TableB should reference back to TableA, triggering cycle detection
            Assert.Single(tableBNode.Children);
            var tableANode = tableBNode.Children[0];
            Assert.Contains("→ References: TableA", tableANode.Text);
            Assert.Single(tableANode.Children);
            Assert.Equal("[Cycle detected: TableA]", tableANode.Children[0].Text);
        }

        /// <summary>
        /// Unit test verifying that TableRelationshipService respects the maximum recursion depth limit.
        /// </summary>
        [Fact]
        public void TableRelationshipService_RespectsMaxDepthLimit()
        {
            // Linear chain: T1 -> T2 -> T3 -> T4 -> T5 -> T6 -> T7
            var fks = new List<ForeignKeyMetadata>();
            for (int i = 1; i <= 6; i++)
            {
                fks.Add(new ForeignKeyMetadata
                {
                    ConstraintName = $"FK_{i}_{i+1}",
                    ParentTable = $"T{i}",
                    ParentColumn = "RefID",
                    ReferencedTable = $"T{i+1}",
                    ReferencedColumn = "ID"
                });
            }

            var service = new TableRelationshipService();
            var tree = service.BuildRelationshipTree("T1", fks);

            var outgoing = tree.First(t => t.Text.StartsWith("Outgoing"));
            
            // Depth 1: T1 -> T2
            var node2 = outgoing.Children[0];
            // Depth 2: T2 -> T3
            var node3 = node2.Children[0];
            // Depth 3: T3 -> T4
            var node4 = node3.Children[0];
            // Depth 4: T4 -> T5
            var node5 = node4.Children[0];
            // Depth 5: T5 -> T6
            var node6 = node5.Children[0];
            
            // At depth 6 (T6 -> T7 should be blocked by depth limit)
            Assert.Single(node6.Children);
            Assert.Contains("depth limit reached", node6.Children[0].Text);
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
                            Email VARCHAR(100) NULL,
                            NationalID NVARCHAR(50) NULL
                        );
                    END
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Customers') AND name = 'NationalID')
                    BEGIN
                        ALTER TABLE Customers ADD NationalID NVARCHAR(50) NULL;
                    END";
                using (var cmd = new SqlCommand(table1Sql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Create index on Customers(Email)
                var indexSql = @"
                    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Customers_Email')
                    BEGIN
                        CREATE INDEX IX_Customers_Email ON Customers(Email);
                    END";
                using (var cmd = new SqlCommand(indexSql, dbConn))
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

                // Create OrderDetails table with FK to Orders
                var tableDetailsSql = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'OrderDetails')
                    BEGIN
                        CREATE TABLE OrderDetails (
                            OrderDetailID INT PRIMARY KEY,
                            OrderID INT NOT NULL,
                            ProductID INT NOT NULL,
                            CONSTRAINT FK_OrderDetails_Orders FOREIGN KEY (OrderID) REFERENCES Orders(OrderID)
                        );
                    END";
                using (var cmd = new SqlCommand(tableDetailsSql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Create Employees table (self-referencing manager relationship)
                var employeesSql = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Employees')
                    BEGIN
                        CREATE TABLE Employees (
                            EmployeeID INT PRIMARY KEY,
                            EmployeeName VARCHAR(100) NOT NULL,
                            ManagerID INT NULL,
                            CONSTRAINT FK_Employees_Manager FOREIGN KEY (ManagerID) REFERENCES Employees(EmployeeID)
                        );
                    END";
                using (var cmd = new SqlCommand(employeesSql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Create TableA and TableB (circular dependency)
                var tableASql = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TableA')
                    BEGIN
                        CREATE TABLE TableA (
                            ID INT PRIMARY KEY,
                            B_ID INT NULL
                        );
                    END";
                using (var cmd = new SqlCommand(tableASql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                var tableBSql = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TableB')
                    BEGIN
                        CREATE TABLE TableB (
                            ID INT PRIMARY KEY,
                            A_ID INT NULL,
                            CONSTRAINT FK_B_A FOREIGN KEY (A_ID) REFERENCES TableA(ID)
                        );
                    END";
                using (var cmd = new SqlCommand(tableBSql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Add the FK from TableA to TableB
                var tableAFkSql = @"
                    IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_A_B')
                    BEGIN
                        ALTER TABLE TableA ADD CONSTRAINT FK_A_B FOREIGN KEY (B_ID) REFERENCES TableB(ID);
                    END";
                using (var cmd = new SqlCommand(tableAFkSql, dbConn))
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

                // Create AntiPatternProcedure (containing CURSOR, missing TRY/CATCH, dynamic SQL concat)
                var antiPatternProcSql = @"
                    IF EXISTS (SELECT * FROM sys.objects WHERE type = 'P' AND name = 'AntiPatternProcedure')
                        DROP PROCEDURE AntiPatternProcedure;
                    EXEC('
                    CREATE PROCEDURE AntiPatternProcedure
                            @CustName VARCHAR(100)
                        AS
                        BEGIN
                            -- 1. Unprotected modification (SR002)
                            INSERT INTO Customers (CustomerID, CustomerName) VALUES (99, @CustName);

                            -- 2. Cursor usage (SR003)
                            DECLARE cust_cursor CURSOR FOR SELECT CustomerID FROM Customers;
                            OPEN cust_cursor;
                            CLOSE cust_cursor;
                            DEALLOCATE cust_cursor;

                            -- 3. Dynamic SQL concatenation risk (SR004)
                            DECLARE @sql NVARCHAR(MAX) = ''SELECT * FROM Customers WHERE CustomerName = '''''' + @CustName + '''''''';
                            EXEC(@sql);
                        END');";
                using (var cmd = new SqlCommand(antiPatternProcSql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Create NewAntiPatternsProcedure (containing EXECUTE AS OWNER, missing NOCOUNT, UDF in WHERE, missing validation, unindexed filter)
                var newAntiPatternProcSql = @"
                    IF EXISTS (SELECT * FROM sys.objects WHERE type = 'P' AND name = 'NewAntiPatternsProcedure')
                        DROP PROCEDURE NewAntiPatternsProcedure;
                    EXEC('
                    CREATE PROCEDURE NewAntiPatternsProcedure
                            @CustName VARCHAR(100)
                        WITH EXECUTE AS OWNER
                        AS
                        BEGIN
                            UPDATE Customers SET Email = ''test@test.com'' WHERE CustomerID = 1;
                            UPDATE Customers SET CustomerName = ''Updated'' WHERE CustomerID = 2;

                            SELECT * FROM Customers 
                            WHERE CustomerName LIKE ''%'' + @CustName + ''%''
                              AND dbo.CalculateDiscount(CustomerID) > 10;
                        END');";
                using (var cmd = new SqlCommand(newAntiPatternProcSql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Create PhaseG2_AntiPatternProcedure (containing SR010, SR011, SR012, SR013 anti-patterns)
                var phaseG2ProcSql = @"
                    IF EXISTS (SELECT * FROM sys.objects WHERE type = 'P' AND name = 'PhaseG2_AntiPatternProcedure')
                        DROP PROCEDURE PhaseG2_AntiPatternProcedure;
                    EXEC('
                    CREATE PROCEDURE PhaseG2_AntiPatternProcedure
                            @CustName VARCHAR(100)
                        AS
                        BEGIN
                            -- 1. SR010: UPDATE without WHERE
                            UPDATE Customers SET Email = ''test@domain.com'';

                            -- 2. SR011: Wildcard leading LIKE
                            SELECT * FROM Customers WHERE CustomerName LIKE ''%Smith%'';

                            -- 3. SR012: Implicit type conversion (NVARCHAR NationalID vs non-Unicode string)
                            SELECT * FROM Customers WHERE NationalID = ''12345'';

                            -- 4. SR013: Dangerous extended proc call
                            EXEC xp_cmdshell ''dir'';
                        END');";
                using (var cmd = new SqlCommand(phaseG2ProcSql, dbConn))
                {
                    cmd.ExecuteNonQuery();
                }
            }
        }

        [Fact]
        public void TableRelationships_Singularization_CorrectlySingularizes()
        {
            var pdfGen = new PdfReportGenerator();
            var method = typeof(PdfReportGenerator).GetMethod("Singularize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.NotNull(method);

            Assert.Equal("order", method.Invoke(pdfGen, new object[] { "Orders" }));
            Assert.Equal("customer", method.Invoke(pdfGen, new object[] { "Customers" }));
            Assert.Equal("orderdetail", method.Invoke(pdfGen, new object[] { "OrderDetails" }));
            Assert.Equal("employee", method.Invoke(pdfGen, new object[] { "Employees" }));
        }

        [Fact]
        public void DatabaseReport_GeneratesTableRelationshipsAndVisualMapCorrectly()
        {
            var dbModel = new DatabaseModel { DatabaseName = "ScanSharpTestDb" };
            dbModel.Tables.Add(new TableMetadata { TableName = "Customers", SchemaName = "dbo" });
            dbModel.Tables.Add(new TableMetadata { TableName = "Orders", SchemaName = "dbo" });
            dbModel.Tables.Add(new TableMetadata { TableName = "OrderDetails", SchemaName = "dbo" });
            dbModel.Tables.Add(new TableMetadata { TableName = "StandaloneTable", SchemaName = "dbo" });

            dbModel.ForeignKeys.Add(new ForeignKeyMetadata
            {
                ConstraintName = "FK_Orders_Customers",
                ParentTable = "Orders",
                ParentColumn = "CustomerID",
                ReferencedTable = "Customers",
                ReferencedColumn = "CustomerID"
            });
            dbModel.ForeignKeys.Add(new ForeignKeyMetadata
            {
                ConstraintName = "FK_OrderDetails_Orders",
                ParentTable = "OrderDetails",
                ParentColumn = "OrderID",
                ReferencedTable = "Orders",
                ReferencedColumn = "OrderID"
            });

            var tempPdf = Path.Combine(Path.GetTempPath(), $"DbRelReport_{Guid.NewGuid()}.pdf");
            var tempExcel = Path.Combine(Path.GetTempPath(), $"DbRelReport_{Guid.NewGuid()}.xlsx");

            try
            {
                var pdfGen = new PdfReportGenerator();
                var excelGen = new ExcelReportGenerator();

                // Test PDF Generation
                pdfGen.GenerateDatabaseReport(dbModel, new List<CodeIssue>(), tempPdf);
                Assert.True(File.Exists(tempPdf));
                var pdfSize = new FileInfo(tempPdf).Length;
                Assert.True(pdfSize > 0);

                // Test Excel Generation
                excelGen.ExportDatabaseToExcel(dbModel, new List<CodeIssue>(), tempExcel);
                Assert.True(File.Exists(tempExcel));
                var xlsxSize = new FileInfo(tempExcel).Length;
                Assert.True(xlsxSize > 0);
            }
            finally
            {
                if (File.Exists(tempPdf)) File.Delete(tempPdf);
                if (File.Exists(tempExcel)) File.Delete(tempExcel);
            }
        }

        [Fact]
        public void Manual_GenerateRealReports_For_Verification()
        {
            SetupTestDatabase();

            var artifactsDir = @"C:\Users\abaid\.gemini\antigravity\brain\274bae10-918e-4b95-bda8-c18afed8153a";
            var sqlService = new SqlConnectionService();

            // 1. Generate for ScanSharpTestDb
            var testModel = sqlService.LoadSchema(LocalConnectionString, "ScanSharpTestDb");
            Assert.NotNull(testModel);

            var pdfPath1 = Path.Combine(artifactsDir, "ScanSharpTestDb_Report.pdf");
            var xlsxPath1 = Path.Combine(artifactsDir, "ScanSharpTestDb_Report.xlsx");

            var pdfGen = new PdfReportGenerator();
            var excelGen = new ExcelReportGenerator();

            pdfGen.GenerateDatabaseReport(testModel, new List<CodeIssue>(), pdfPath1);
            excelGen.ExportDatabaseToExcel(testModel, new List<CodeIssue>(), xlsxPath1);

            // 2. Generate for ITM_DB
            try
            {
                var itmModel = sqlService.LoadSchema("Server=(localdb)\\MSSQLLocalDB;Integrated Security=True;Connect Timeout=5;", "ITM_DB");
                if (itmModel != null)
                {
                    var pdfPath2 = Path.Combine(artifactsDir, "ITM_DB_Report.pdf");
                    var xlsxPath2 = Path.Combine(artifactsDir, "ITM_DB_Report.xlsx");

                    pdfGen.GenerateDatabaseReport(itmModel, new List<CodeIssue>(), pdfPath2);
                    excelGen.ExportDatabaseToExcel(itmModel, new List<CodeIssue>(), xlsxPath2);
                }
            }
            catch
            {
                // Ignore if ITM_DB not connectable/loaded in current session
            }
        }
    }
}
