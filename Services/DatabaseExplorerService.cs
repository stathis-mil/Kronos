using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Linq;
using Kronos.Services;

namespace Kronos.Services
{
    public class DatabaseExplorerService
    {
        /// <summary>
        /// Connection string σε read-only mode για ασφαλή περιήγηση/queries
        /// από τον Database Explorer. Ακόμα και αν ξεπεραστεί ο validator
        /// των SQL strings, το SQLite θα απορρίψει οποιαδήποτε εντολή εγγραφής.
        /// </summary>
        private static string ReadOnlyConnectionString =>
            $"Data Source={AppPaths.DbPath};Version=3;Read Only=True;";

        /// <summary>
        /// Ανοίγει read-only connection και εφαρμόζει επιπλέον PRAGMA query_only = 1
        /// ως δεύτερη γραμμή άμυνας σε περίπτωση custom builds του SQLite.
        /// </summary>
        private static SQLiteConnection OpenReadOnly()
        {
            var connection = new SQLiteConnection(ReadOnlyConnectionString);
            connection.Open();
            try
            {
                using var pragma = new SQLiteCommand("PRAGMA query_only = 1;", connection);
                pragma.ExecuteNonQuery();
            }
            catch
            {
                // Το Read Only=True είναι ήδη αρκετό — αν αποτύχει το PRAGMA, προχωράμε.
            }
            return connection;
        }

        public class TableInfo
        {
            public string Name { get; set; } = string.Empty;
            public int RowCount { get; set; }
            public List<ColumnInfo> Columns { get; set; } = new();
        }

        public class ColumnInfo
        {
            public string Name { get; set; } = string.Empty;
            public string Type { get; set; } = string.Empty;
            public bool IsNullable { get; set; }
            public bool IsPrimaryKey { get; set; }
        }

        public static List<TableInfo> GetAllTables()
        {
            var tables = new List<TableInfo>();

            try
            {
                using var connection = OpenReadOnly();

                // Get all table names
                var tablesQuery = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
                using var tablesCommand = new SQLiteCommand(tablesQuery, connection);
                using var tablesReader = tablesCommand.ExecuteReader();

                while (tablesReader.Read())
                {
                    var tableName = tablesReader.GetString(0);
                    var tableInfo = new TableInfo { Name = tableName };

                    // Validate table name before using it
                    if (!ValidationHelper.IsValidTableName(tableName))
                    {
                        AppLog.Warn("Skipping invalid table name: {TableName}", tableName);
                        continue;
                    }

                    // Get row count - escape brackets for safety
                    var escapedTableName = tableName.Replace("]", "]]");
                    var countQuery = $"SELECT COUNT(*) FROM [{escapedTableName}]";
                    using var countCommand = new SQLiteCommand(countQuery, connection);
                    tableInfo.RowCount = Convert.ToInt32(countCommand.ExecuteScalar());

                    // Get column information - escape brackets for safety
                    var pragmaQuery = $"PRAGMA table_info([{escapedTableName}])";
                    using var pragmaCommand = new SQLiteCommand(pragmaQuery, connection);
                    using var pragmaReader = pragmaCommand.ExecuteReader();

                    while (pragmaReader.Read())
                    {
                        var columnInfo = new ColumnInfo
                        {
                            Name = pragmaReader.GetString(1), // cid, name, type, notnull, dflt_value, pk
                            Type = pragmaReader.GetString(2),
                            IsNullable = pragmaReader.GetInt32(3) == 0,
                            IsPrimaryKey = pragmaReader.GetInt32(5) == 1
                        };
                        tableInfo.Columns.Add(columnInfo);
                    }

                    tables.Add(tableInfo);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error retrieving tables from database");
            }

            return tables;
        }

        public static DataTable GetTableData(string tableName, int limit = 1000, int offset = 0)
        {
            var dataTable = new DataTable();

            try
            {
                // Validate table name
                if (!ValidationHelper.IsValidTableName(tableName))
                {
                    AppLog.Warn("GetTableData: invalid table name {TableName}", tableName);
                    return dataTable;
                }

                // Validate limit and offset
                if (limit < 0 || limit > 10000) limit = 1000; // Max 10000 rows
                if (offset < 0) offset = 0;

                using var connection = OpenReadOnly();

                // Use parameterized query for table name (whitelisted)
                var query = $"SELECT * FROM [{tableName.Replace("]", "]]")}] LIMIT {limit} OFFSET {offset}";
                using var adapter = new SQLiteDataAdapter(query, connection);
                adapter.Fill(dataTable);
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error reading data from table {TableName}", tableName);
            }

            return dataTable;
        }

        public static int GetTableRowCount(string tableName)
        {
            try
            {
                // Validate table name
                if (!ValidationHelper.IsValidTableName(tableName))
                {
                    AppLog.Warn("GetTableRowCount: invalid table name {TableName}", tableName);
                    return 0;
                }

                using var connection = OpenReadOnly();

                // Use parameterized query for table name (whitelisted)
                var query = $"SELECT COUNT(*) FROM [{tableName.Replace("]", "]]")}]";
                using var command = new SQLiteCommand(query, connection);
                return Convert.ToInt32(command.ExecuteScalar());
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error counting rows in table {TableName}", tableName);
                return 0;
            }
        }

        public static bool ExecuteQuery(string query, out string errorMessage)
        {
            errorMessage = string.Empty;

            try
            {
                // Security: Only allow admins to execute arbitrary queries
                if (!AuthService.IsAdmin())
                {
                    errorMessage = "Μόνο οι διαχειριστές μπορούν να εκτελέσουν SQL queries";
                    AppLog.Warn("Unauthorized SQL query execution attempt by {User}", AuthService.CurrentUser?.Username);
                    return false;
                }

                // Validate query - only allow safe operations
                // For safety, we restrict to SELECT queries only in this method
                // For other operations, use specific service methods
                if (!ValidationHelper.IsValidSelectQuery(query))
                {
                    errorMessage = "Μη επιτρεπτή SQL εντολή. Επιτρέπονται μόνο SELECT queries";
                    AppLog.Warn("Invalid SQL query attempted: {Query}", query.Substring(0, Math.Min(100, query.Length)));
                    return false;
                }

                // Read-only connection: ακόμα και αν περάσει κάτι επικίνδυνο από τον validator,
                // το SQLite engine απορρίπτει κάθε write operation.
                using var connection = OpenReadOnly();

                using var command = new SQLiteCommand(query, connection);
                command.ExecuteNonQuery();
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = $"Σφάλμα: {ex.Message}";
                AppLog.Error(ex, "Error executing SQL query");
                return false;
            }
        }

        public static DataTable ExecuteSelectQuery(string query, out string errorMessage)
        {
            errorMessage = string.Empty;
            var dataTable = new DataTable();

            try
            {
                // Security: Only allow admins to execute arbitrary SELECT queries
                if (!AuthService.IsAdmin())
                {
                    errorMessage = "Μόνο οι διαχειριστές μπορούν να εκτελέσουν SQL queries";
                    AppLog.Warn("Unauthorized SELECT execution attempt by {User}", AuthService.CurrentUser?.Username);
                    return dataTable;
                }

                // Validate query - only allow SELECT statements
                if (!ValidationHelper.IsValidSelectQuery(query))
                {
                    errorMessage = "Μη επιτρεπτή SQL εντολή. Επιτρέπονται μόνο SELECT queries";
                    AppLog.Warn("Invalid SELECT query attempted: {Query}", query.Substring(0, Math.Min(100, query.Length)));
                    return dataTable;
                }

                using var connection = OpenReadOnly();

                using var adapter = new SQLiteDataAdapter(query, connection);
                adapter.Fill(dataTable);
            }
            catch (Exception ex)
            {
                errorMessage = $"Σφάλμα: {ex.Message}";
                AppLog.Error(ex, "Error executing SELECT query");
            }

            return dataTable;
        }
    }
}

