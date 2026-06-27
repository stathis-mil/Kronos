using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Kronos.Services
{
    public class UniversalMigrationService
    {
        private static string GetProjectRoot()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (baseDir.Contains("bin\\Debug") || baseDir.Contains("bin/Debug"))
            {
                return Path.GetFullPath(Path.Combine(baseDir, "..", "..", ".."));
            }
            return baseDir;
        }

        private static string TaxFolderPath = Path.Combine(GetProjectRoot(), "Tax");

        public static MigrationStats MigrateTable(string tableName, string? targetTableName = null)
        {
            var stats = new MigrationStats
            {
                SourceTable = tableName,
                TargetTable = targetTableName ?? tableName
            };

            try
            {
                var sqlFile = Path.Combine(TaxFolderPath, $"dbo.{tableName}.Table.sql");
                if (!File.Exists(sqlFile))
                {
                    stats.ErrorMessage = $"File not found: {sqlFile}";
                    return stats;
                }

                var content = File.ReadAllText(sqlFile, System.Text.Encoding.UTF8);
                
                // Get table schema from our database
                var targetColumns = GetTableColumns(stats.TargetTable);
                if (!targetColumns.Any())
                {
                    stats.ErrorMessage = $"Target table '{stats.TargetTable}' does not exist in database";
                    return stats;
                }

                // Parse INSERT statements
                var insertPattern = $@"INSERT\s+\[dbo\]\.\[{Regex.Escape(tableName)}\]\s*\([^)]+\)\s*VALUES\s*\(([\s\S]+?)\)\s*(?:GO|$)";
                var matches = Regex.Matches(content, insertPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);

                if (matches.Count == 0)
                {
                    stats.ErrorMessage = "No INSERT statements found";
                    return stats;
                }

                // Get source column names from first INSERT
                var firstInsertMatch = Regex.Match(content, 
                    $@"INSERT\s+\[dbo\]\.\[{Regex.Escape(tableName)}\]\s*\(([^)]+)\)", 
                    RegexOptions.IgnoreCase);
                
                if (!firstInsertMatch.Success)
                {
                    stats.ErrorMessage = "Could not parse column names from INSERT statement";
                    return stats;
                }

                var sourceColumns = ParseColumnList(firstInsertMatch.Groups[1].Value);

                // Migrate each row
                foreach (Match match in matches)
                {
                    try
                    {
                        var values = MigrationService.ParseInsertValues(match.Groups[1].Value);
                        if (values.Count != sourceColumns.Count)
                        {
                            stats.Skipped++;
                            continue;
                        }

                        if (InsertRow(stats.TargetTable, sourceColumns, values, targetColumns))
                        {
                            stats.Migrated++;
                        }
                        else
                        {
                            stats.Skipped++;
                        }
                    }
                    catch (Exception ex)
                    {
                        stats.Errors++;
                        if (stats.ErrorMessages.Count < 10)
                        {
                            stats.ErrorMessages.Add(ex.Message);
                        }
                    }
                }

                stats.Success = stats.Errors == 0;
            }
            catch (Exception ex)
            {
                stats.ErrorMessage = ex.Message;
            }

            return stats;
        }

        private static List<string> GetTableColumns(string tableName)
        {
            var columns = new List<string>();
            try
            {
                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();
                
                var query = $"PRAGMA table_info([{tableName}])";
                using var command = new SQLiteCommand(query, connection);
                using var reader = command.ExecuteReader();
                
                while (reader.Read())
                {
                    columns.Add(reader.GetString(1)); // Column name is at index 1
                }
            }
            catch
            {
                // Table doesn't exist or error
            }
            
            return columns;
        }

        private static List<string> ParseColumnList(string columnList)
        {
            var columns = new List<string>();
            var matches = Regex.Matches(columnList, @"\[(\w+)\]", RegexOptions.IgnoreCase);
            foreach (Match match in matches)
            {
                columns.Add(match.Groups[1].Value);
            }
            return columns;
        }

        private static bool InsertRow(string tableName, List<string> sourceColumns, List<string> values, List<string> targetColumns)
        {
            try
            {
                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();

                // Build INSERT statement
                var insertColumns = new List<string>();
                var insertValues = new List<string>();
                var parameters = new Dictionary<string, object>();

                for (int i = 0; i < sourceColumns.Count && i < values.Count; i++)
                {
                    var sourceCol = sourceColumns[i];
                    var value = MigrationService.CleanValue(values[i]);
                    
                    // Find matching target column (case-insensitive)
                    var targetCol = targetColumns.FirstOrDefault(c => 
                        c.Equals(sourceCol, StringComparison.OrdinalIgnoreCase));
                    
                    if (targetCol == null)
                    {
                        continue; // Skip if column doesn't exist in target
                    }

                    insertColumns.Add($"[{targetCol}]");
                    
                    if (string.IsNullOrWhiteSpace(value) || value.Equals("NULL", StringComparison.OrdinalIgnoreCase))
                    {
                        insertValues.Add("NULL");
                    }
                    else
                    {
                        var paramName = $"@p{i}";
                        insertValues.Add(paramName);
                        
                        // Try to convert value to appropriate type
                        var convertedValue = ConvertValue(value, targetCol, targetColumns);
                        parameters[paramName] = convertedValue ?? DBNull.Value;
                    }
                }

                if (!insertColumns.Any())
                {
                    return false;
                }

                var sql = $"INSERT OR IGNORE INTO [{tableName}] ({string.Join(", ", insertColumns)}) VALUES ({string.Join(", ", insertValues)})";
                
                using var command = new SQLiteCommand(sql, connection);
                foreach (var param in parameters)
                {
                    command.Parameters.AddWithValue(param.Key, param.Value);
                }

                command.ExecuteNonQuery();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error inserting row into {tableName}: {ex.Message}");
                return false;
            }
        }

        private static object? ConvertValue(string value, string columnName, List<string> allColumns)
        {
            // Remove quotes if present
            value = value.Trim().TrimStart('N').TrimStart('\'').TrimEnd('\'');
            
            // Check if it's a number
            if (int.TryParse(value, out var intVal))
            {
                return intVal;
            }
            
            if (double.TryParse(value, out var doubleVal))
            {
                return doubleVal;
            }
            
            // Check if it's a date
            if (DateTime.TryParse(value, out var dateVal))
            {
                return dateVal;
            }
            
            // Check if column name suggests it's a boolean/bit
            if (columnName.ToUpper().Contains("BIT") || columnName.ToUpper().Contains("BOOL"))
            {
                if (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase))
                {
                    return 1;
                }
                return 0;
            }
            
            // Default to string
            return value;
        }

        public class MigrationStats
        {
            public string SourceTable { get; set; } = string.Empty;
            public string TargetTable { get; set; } = string.Empty;
            public int Migrated { get; set; }
            public int Skipped { get; set; }
            public int Errors { get; set; }
            public bool Success { get; set; }
            public string ErrorMessage { get; set; } = string.Empty;
            public List<string> ErrorMessages { get; set; } = new();
        }
    }
}

