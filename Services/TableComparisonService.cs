using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kronos.Services
{
    public static class TableComparisonService
    {
        private static string TaxFolderPath => Path.Combine(
            Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? "",
            "..", "..", "..", "Tax"
        );

        public static string GetProjectRoot()
        {
            var currentDir = Directory.GetCurrentDirectory();
            var projectRoot = currentDir;
            
            // Try to find the .csproj file
            while (!string.IsNullOrEmpty(projectRoot))
            {
                if (File.Exists(Path.Combine(projectRoot, "Kronos.csproj")))
                {
                    return projectRoot;
                }
                var parent = Directory.GetParent(projectRoot);
                if (parent == null) break;
                projectRoot = parent.FullName;
            }
            
            return currentDir;
        }

        public static ComparisonResult CompareTables()
        {
            var result = new ComparisonResult();
            
            // Get tables from Tax folder
            var taxTables = GetTaxTables();
            result.TaxTables = taxTables;
            
            // Get tables from our database
            var ourTables = GetOurDatabaseTables();
            result.OurTables = ourTables;
            
            // Find matches
            result.MatchedTables = taxTables.Intersect(ourTables, StringComparer.OrdinalIgnoreCase).ToList();
            
            // Find tables only in Tax
            result.OnlyInTax = taxTables.Except(ourTables, StringComparer.OrdinalIgnoreCase).ToList();
            
            // Find tables only in our database
            result.OnlyInOurDb = ourTables.Except(taxTables, StringComparer.OrdinalIgnoreCase).ToList();
            
            // Define known mappings (Tax table name -> Our table name)
            result.TableMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "PARTY", "Clients" },
                { "OBLIGATIONS", "Obligations" },
                { "DOCUMENTS", "Documents" },
                { "USERS", "Users" }
            };
            
            return result;
        }

        private static List<string> GetTaxTables()
        {
            var tables = new List<string>();
            var projectRoot = GetProjectRoot();
            var taxFolder = Path.Combine(projectRoot, "Tax");
            
            if (!Directory.Exists(taxFolder))
            {
                return tables;
            }
            
            var sqlFiles = Directory.GetFiles(taxFolder, "*.sql", SearchOption.TopDirectoryOnly);
            
            foreach (var file in sqlFiles)
            {
                var fileName = Path.GetFileName(file);
                // Extract table name from filename like "dbo.PARTY.Table.sql" -> "PARTY"
                var match = Regex.Match(fileName, @"dbo\.([^.]+)\.Table\.sql", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    var tableName = match.Groups[1].Value;
                    tables.Add(tableName);
                }
            }
            
            return tables.OrderBy(t => t).ToList();
        }

        private static List<string> GetOurDatabaseTables()
        {
            var tables = new List<string>();
            
            try
            {
                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();
                
                var query = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
                
                using var command = new SQLiteCommand(query, connection);
                using var reader = command.ExecuteReader();
                
                while (reader.Read())
                {
                    var tableName = reader.GetString(0);
                    tables.Add(tableName);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error getting tables from database: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Connection string: {DatabaseService.ConnectionString}");
                System.Diagnostics.Debug.WriteLine($"Database file exists: {System.IO.File.Exists(DatabaseService.ConnectionString.Replace("Data Source=", "").Replace(";Version=3;", ""))}");
            }
            
            return tables;
        }

        public class ComparisonResult
        {
            public List<string> TaxTables { get; set; } = new();
            public List<string> OurTables { get; set; } = new();
            public List<string> MatchedTables { get; set; } = new();
            public List<string> OnlyInTax { get; set; } = new();
            public List<string> OnlyInOurDb { get; set; } = new();
            public Dictionary<string, string> TableMappings { get; set; } = new(); // Tax table -> Our table
        }
    }
}

