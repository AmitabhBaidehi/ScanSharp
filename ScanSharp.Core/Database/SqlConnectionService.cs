using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using ScanSharp.Core.Models.Database;

namespace ScanSharp.Core.Database
{
    /// <summary>
    /// Custom exception for database operations containing translated user-friendly messages.
    /// </summary>
    public class DatabaseException : Exception
    {
        /// <summary>
        /// Instantiates a new DatabaseException.
        /// </summary>
        public DatabaseException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>
    /// Service managing SQL Server connections and metadata querying.
    /// </summary>
    public class SqlConnectionService
    {
        /// <summary>
        /// Builds connection string from connection parameters.
        /// </summary>
        public string GetConnectionString(string server, bool useWindowsAuth, string username, string password, string initialCatalog = "master", int timeout = 15)
        {
            var builder = new SqlConnectionStringBuilder
            {
                DataSource = server,
                InitialCatalog = initialCatalog,
                ConnectTimeout = timeout
            };

            if (useWindowsAuth)
            {
                builder.IntegratedSecurity = true;
            }
            else
            {
                builder.UserID = username;
                builder.Password = password;
            }

            return builder.ConnectionString;
        }

        /// <summary>
        /// Tests database connection and queries instance version.
        /// </summary>
        public string TestConnectionAndGetVersion(string connectionString)
        {
            try
            {
                using (var conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand("SELECT CAST(SERVERPROPERTY('ProductVersion') AS VARCHAR(50))", conn))
                    {
                        return cmd.ExecuteScalar()?.ToString() ?? "unknown";
                    }
                }
            }
            catch (SqlException ex)
            {
                throw TranslateSqlException(ex);
            }
            catch (Exception ex)
            {
                throw new DatabaseException("An unexpected error occurred while connecting to the database server.", ex);
            }
        }

        /// <summary>
        /// Lists accessible databases the user has HAS_DBACCESS to.
        /// </summary>
        public List<string> ListDatabases(string connectionString)
        {
            try
            {
                var dbs = new List<string>();
                using (var conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    var query = "SELECT name FROM sys.databases WHERE HAS_DBACCESS(name) = 1 AND state = 0 ORDER BY name;";
                    using (var cmd = new SqlCommand(query, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            dbs.Add(reader.GetString(0));
                        }
                    }
                }
                return dbs;
            }
            catch (SqlException ex)
            {
                throw TranslateSqlException(ex);
            }
            catch (Exception ex)
            {
                throw new DatabaseException("An unexpected error occurred while listing databases.", ex);
            }
        }

        /// <summary>
        /// Queries and loads database metadata objects.
        /// </summary>
        public DatabaseModel LoadSchema(string connectionString, string databaseName)
        {
            try
            {
                var builder = new SqlConnectionStringBuilder(connectionString)
                {
                    InitialCatalog = databaseName
                };
                var dbConnStr = builder.ConnectionString;

                // Capture version during initialization
                var version = TestConnectionAndGetVersion(dbConnStr);
                var model = new DatabaseModel 
                { 
                    DatabaseName = databaseName,
                    ServerVersion = version
                };

                using (var conn = new SqlConnection(dbConnStr))
                {
                    conn.Open();

                    // 1. Load Tables and Columns
                    var tablesMap = new Dictionary<string, TableMetadata>();
                    var tableQuery = @"
                        SELECT 
                            t.name AS TableName,
                            SCHEMA_NAME(t.schema_id) AS SchemaName,
                            c.name AS ColumnName,
                            type_name(c.user_type_id) AS DataType,
                            c.is_nullable AS IsNullable,
                            ISNULL((SELECT TOP 1 1 FROM sys.index_columns ic 
                                    JOIN sys.indexes i ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                                    WHERE ic.object_id = t.object_id AND ic.column_id = c.column_id AND i.is_primary_key = 1), 0) AS IsPrimaryKey,
                            ISNULL((SELECT TOP 1 1 FROM sys.foreign_key_columns fkc
                                    WHERE fkc.parent_object_id = t.object_id AND fkc.parent_column_id = c.column_id), 0) AS IsForeignKey
                        FROM sys.tables t
                        JOIN sys.columns c ON t.object_id = c.object_id
                        ORDER BY SchemaName, TableName, c.column_id;";

                    using (var cmd = new SqlCommand(tableQuery, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var tableName = reader.GetString(0);
                            var schemaName = reader.GetString(1);
                            var columnName = reader.GetString(2);
                            var dataType = reader.GetString(3);
                            var isNullable = reader.GetBoolean(4);
                            var isPrimaryKey = reader.GetInt32(5) == 1;
                            var isForeignKey = reader.GetInt32(6) == 1;

                            var fullKey = $"{schemaName}.{tableName}";
                            if (!tablesMap.TryGetValue(fullKey, out var table))
                            {
                                table = new TableMetadata { SchemaName = schemaName, TableName = tableName };
                                tablesMap[fullKey] = table;
                                model.Tables.Add(table);
                            }

                            table.Columns.Add(new ColumnMetadata
                            {
                                ColumnName = columnName,
                                DataType = dataType,
                                IsNullable = isNullable,
                                IsPrimaryKey = isPrimaryKey,
                                IsForeignKey = isForeignKey
                            });
                        }
                    }

                    // 2. Load Stored Procedures and Functions
                    var objMap = new Dictionary<string, SqlObjectMetadata>();
                    var objQuery = @"
                        SELECT 
                            o.name AS ObjectName,
                            SCHEMA_NAME(o.schema_id) AS SchemaName,
                            o.type_desc AS ObjectType,
                            CAST(CASE WHEN m.definition IS NULL AND m.object_id IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS IsEncrypted
                        FROM sys.objects o
                        LEFT JOIN sys.sql_modules m ON o.object_id = m.object_id
                        WHERE o.type IN ('P', 'FN', 'IF', 'TF') AND o.is_ms_shipped = 0;";

                    using (var cmd = new SqlCommand(objQuery, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var objName = reader.GetString(0);
                            var schemaName = reader.GetString(1);
                            var objTypeDesc = reader.GetString(2);
                            var isEncrypted = reader.GetBoolean(3);

                            var fullKey = $"{schemaName}.{objName}";
                            var objType = objTypeDesc.Contains("FUNCTION") ? "FUNCTION" : "PROCEDURE";

                            var sqlObj = new SqlObjectMetadata
                            {
                                ObjectName = objName,
                                SchemaName = schemaName,
                                ObjectType = objType,
                                IsEncrypted = isEncrypted
                            };
                            objMap[fullKey] = sqlObj;
                            model.Objects.Add(sqlObj);
                        }
                    }

                    // Load Parameters
                    var paramQuery = @"
                        SELECT 
                            o.name AS ObjectName,
                            SCHEMA_NAME(o.schema_id) AS SchemaName,
                            p.name AS ParameterName,
                            type_name(p.user_type_id) AS ParameterType
                        FROM sys.objects o
                        JOIN sys.parameters p ON o.object_id = p.object_id
                        WHERE o.type IN ('P', 'FN', 'IF', 'TF') AND o.is_ms_shipped = 0
                        ORDER BY SchemaName, ObjectName, p.parameter_id;";

                    using (var cmd = new SqlCommand(paramQuery, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var objName = reader.GetString(0);
                            var schemaName = reader.GetString(1);
                            var paramName = reader.GetString(2);
                            var paramType = reader.GetString(3);

                            var fullKey = $"{schemaName}.{objName}";
                            if (objMap.TryGetValue(fullKey, out var sqlObj))
                            {
                                sqlObj.Parameters.Add($"{paramName} {paramType}");
                            }
                        }
                    }

                    // 3. Load Foreign Key Relationships
                    var fkQuery = @"
                        SELECT 
                            fk.name AS ConstraintName,
                            tp.name AS ParentTable,
                            cp.name AS ParentColumn,
                            tr.name AS ReferencedTable,
                            cr.name AS ReferencedColumn
                        FROM sys.foreign_keys fk
                        JOIN sys.tables tp ON fk.parent_object_id = tp.object_id
                        JOIN sys.tables tr ON fk.referenced_object_id = tr.object_id
                        JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                        JOIN sys.columns cp ON fkc.parent_object_id = cp.object_id AND fkc.parent_column_id = cp.column_id
                        JOIN sys.columns cr ON fkc.referenced_object_id = cr.object_id AND fkc.referenced_column_id = cr.column_id;";

                    using (var cmd = new SqlCommand(fkQuery, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            model.ForeignKeys.Add(new ForeignKeyMetadata
                            {
                                ConstraintName = reader.GetString(0),
                                ParentTable = reader.GetString(1),
                                ParentColumn = reader.GetString(2),
                                ReferencedTable = reader.GetString(3),
                                ReferencedColumn = reader.GetString(4)
                            });
                        }
                    }

                    // 4. Load Indexed Columns
                    var indexQuery = @"
                        SELECT 
                            SCHEMA_NAME(o.schema_id) AS SchemaName,
                            o.name AS TableName,
                            c.name AS ColumnName
                        FROM sys.indexes i
                        JOIN sys.objects o ON i.object_id = o.object_id
                        JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
                        JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
                        WHERE o.type = 'U' AND i.is_disabled = 0;";

                    using (var cmd = new SqlCommand(indexQuery, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var schemaName = reader.GetString(0);
                            var tableName = reader.GetString(1);
                            var columnName = reader.GetString(2);

                            var fullKey = $"{schemaName}.{tableName}";
                            var tableMeta = model.Tables.FirstOrDefault(t => string.Equals(t.FullName, fullKey, StringComparison.OrdinalIgnoreCase));
                            if (tableMeta != null)
                            {
                                tableMeta.IndexedColumns.Add(columnName);
                            }
                        }
                    }
                }

                return model;
            }
            catch (SqlException ex)
            {
                throw TranslateSqlException(ex);
            }
            catch (Exception ex)
            {
                throw new DatabaseException("An unexpected error occurred while loading schema.", ex);
            }
        }

        /// <summary>
        /// Retrieves the raw T-SQL definition text for a stored procedure or function.
        /// Handles encryption and permission checks gracefully.
        /// </summary>
        public string GetRoutineDefinition(string connectionString, string schemaName, string objectName, out string statusMessage)
        {
            statusMessage = string.Empty;
            try
            {
                using (var conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    // Query is_encrypted flag from sys.sql_modules
                    var checkQuery = @"
                        SELECT 
                            o.type,
                            CAST(CASE WHEN m.definition IS NULL AND m.object_id IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS IsEncrypted
                        FROM sys.objects o
                        LEFT JOIN sys.sql_modules m ON o.object_id = m.object_id
                        WHERE o.name = @ObjectName AND SCHEMA_NAME(o.schema_id) = @SchemaName;";

                    bool isEncrypted = false;
                    using (var cmd = new SqlCommand(checkQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("@ObjectName", objectName);
                        cmd.Parameters.AddWithValue("@SchemaName", schemaName);
                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                isEncrypted = reader.GetBoolean(1);
                            }
                            else
                            {
                                statusMessage = "Object not found.";
                                return null;
                            }
                        }
                    }

                    if (isEncrypted)
                    {
                        statusMessage = "Cannot analyze: Stored procedure is encrypted";
                        return null;
                    }

                    // Query using OBJECT_DEFINITION
                    var defQuery = "SELECT OBJECT_DEFINITION(OBJECT_ID(@FullName));";
                    using (var cmd = new SqlCommand(defQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("@FullName", $"{schemaName}.{objectName}");
                        var result = cmd.ExecuteScalar();
                        if (result == null || result == DBNull.Value)
                        {
                            statusMessage = "Source unavailable: insufficient permissions";
                            return null;
                        }

                        return result.ToString();
                    }
                }
            }
            catch (SqlException ex)
            {
                statusMessage = $"Database error: {ex.Message}";
                return null;
            }
            catch (Exception ex)
            {
                statusMessage = $"Unexpected error: {ex.Message}";
                return null;
            }
        }

        private static DatabaseException TranslateSqlException(SqlException ex)
        {
            switch (ex.Number)
            {
                case 18456:
                    return new DatabaseException("Wrong credentials: Login failed for user. Please check your username and password.", ex);
                case 4060:
                    return new DatabaseException("Database does not exist: Cannot open the requested database.", ex);
                case -1: // Connection timeout
                case 2:  // Server not found
                case 53: // Server unreachable
                case 258:
                    return new DatabaseException("Server unreachable or connection timeout: Could not connect to SQL Server.", ex);
                default:
                    return new DatabaseException($"Database error: {ex.Message} (Error Code: {ex.Number})", ex);
            }
        }
    }
}
