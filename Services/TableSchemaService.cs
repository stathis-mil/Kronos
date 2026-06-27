using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Kronos.Services
{
    public class TableSchemaService
    {
        public class TableSchema
        {
            public string TableName { get; set; } = string.Empty;
            public string FileName { get; set; } = string.Empty;
            public List<ColumnInfo> Columns { get; set; } = new();
            public int RowCount { get; set; } = 0;
            public string Description { get; set; } = string.Empty;
        }

        public class ColumnInfo
        {
            public string Name { get; set; } = string.Empty;
            public string Type { get; set; } = string.Empty;
            public bool IsNullable { get; set; } = true;
            public bool IsPrimaryKey { get; set; } = false;
            public string? DefaultValue { get; set; }
        }

        public static List<TableSchema> GetAllTableSchemas()
        {
            var schemas = new List<TableSchema>();
            var projectRoot = TableComparisonService.GetProjectRoot();
            var taxFolder = Path.Combine(projectRoot, "Tax");

            if (!Directory.Exists(taxFolder))
            {
                return schemas;
            }

            var sqlFiles = Directory.GetFiles(taxFolder, "*.Table.sql", SearchOption.TopDirectoryOnly)
                .OrderBy(f => Path.GetFileName(f))
                .ToList();

            foreach (var file in sqlFiles)
            {
                var schema = ParseTableSchema(file);
                if (schema != null)
                {
                    schemas.Add(schema);
                }
            }

            return schemas;
        }

        private static TableSchema? ParseTableSchema(string filePath)
        {
            try
            {
                var fileName = Path.GetFileName(filePath);
                var match = Regex.Match(fileName, @"dbo\.([^.]+)\.Table\.sql", RegexOptions.IgnoreCase);
                if (!match.Success)
                {
                    return null;
                }

                var tableName = match.Groups[1].Value;
                var content = File.ReadAllText(filePath, Encoding.UTF8);
                
                var schema = new TableSchema
                {
                    TableName = tableName,
                    FileName = fileName
                };

                // Extract CREATE TABLE statement
                var createTableMatch = Regex.Match(content, 
                    @"CREATE\s+TABLE\s+\[?dbo\]?\.\[?(\w+)\]?\s*\(([\s\S]+?)\)", 
                    RegexOptions.IgnoreCase);

                if (createTableMatch.Success)
                {
                    var columnsSection = createTableMatch.Groups[2].Value;
                    schema.Columns = ParseColumns(columnsSection);
                    
                    // Extract PRIMARY KEY from CONSTRAINT if exists
                    var pkMatch = Regex.Match(content, 
                        @"CONSTRAINT\s+\[?\w+\]?\s+PRIMARY\s+KEY\s+(?:CLUSTERED\s+)?\(([^)]+)\)", 
                        RegexOptions.IgnoreCase);
                    
                    if (pkMatch.Success)
                    {
                        var pkColumns = pkMatch.Groups[1].Value;
                        // Extract column names from PRIMARY KEY constraint
                        var pkColumnMatches = Regex.Matches(pkColumns, @"\[(\w+)\]", RegexOptions.IgnoreCase);
                        foreach (Match pkColMatch in pkColumnMatches)
                        {
                            var pkColName = pkColMatch.Groups[1].Value;
                            var col = schema.Columns.FirstOrDefault(c => 
                                c.Name.Equals(pkColName, StringComparison.OrdinalIgnoreCase));
                            if (col != null)
                            {
                                col.IsPrimaryKey = true;
                            }
                        }
                    }
                }

                // Count INSERT statements to estimate row count
                var insertMatches = Regex.Matches(content, @"INSERT\s+\[?dbo\]?\.\[?" + Regex.Escape(tableName) + @"\]?", RegexOptions.IgnoreCase);
                schema.RowCount = insertMatches.Count;

                return schema;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error parsing schema for {filePath}: {ex.Message}");
                return null;
            }
        }

        private static List<ColumnInfo> ParseColumns(string columnsSection)
        {
            var columns = new List<ColumnInfo>();
            
            // Split by comma, but be careful with nested parentheses
            var lines = columnsSection.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            var currentColumn = new StringBuilder();
            var parenDepth = 0;
            var inConstraint = false;

            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                
                // Skip CONSTRAINT definitions entirely
                if (trimmedLine.StartsWith("CONSTRAINT", StringComparison.OrdinalIgnoreCase))
                {
                    inConstraint = true;
                    continue;
                }
                
                // Skip lines that are part of a CONSTRAINT
                if (inConstraint)
                {
                    // Check if this is the end of the constraint (closing parenthesis or end of constraint)
                    if (trimmedLine.Contains(")") && !trimmedLine.Contains("("))
                    {
                        inConstraint = false;
                    }
                    continue;
                }
                
                if (string.IsNullOrWhiteSpace(trimmedLine) || 
                    trimmedLine.StartsWith("PRIMARY KEY", StringComparison.OrdinalIgnoreCase) ||
                    trimmedLine.StartsWith("WITH", StringComparison.OrdinalIgnoreCase) ||
                    trimmedLine.StartsWith("ON [PRIMARY]", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var c in line)
                {
                    if (c == '(') parenDepth++;
                    if (c == ')') parenDepth--;
                    
                    if (c == ',' && parenDepth == 0 && currentColumn.Length > 0)
                    {
                        var columnStr = currentColumn.ToString().Trim();
                        if (!string.IsNullOrWhiteSpace(columnStr))
                        {
                            var column = ParseColumn(columnStr);
                            if (column != null)
                            {
                                columns.Add(column);
                            }
                        }
                        currentColumn.Clear();
                    }
                    else if (c != ',' || parenDepth > 0)
                    {
                        currentColumn.Append(c);
                    }
                }
                
                if (parenDepth == 0 && currentColumn.Length > 0 && !line.Contains(','))
                {
                    currentColumn.Append(" ");
                }
            }

            // Add last column if exists
            if (currentColumn.Length > 0)
            {
                var columnStr = currentColumn.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(columnStr))
                {
                    var column = ParseColumn(columnStr);
                    if (column != null)
                    {
                        columns.Add(column);
                    }
                }
            }

            return columns;
        }

        private static ColumnInfo? ParseColumn(string columnDef)
        {
            try
            {
                // Skip CONSTRAINT definitions
                if (columnDef.Trim().StartsWith("CONSTRAINT", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                // Pattern: [ColumnName] [Type] [NULL/NOT NULL] [DEFAULT value] [PRIMARY KEY]
                var match = Regex.Match(columnDef, 
                    @"\[?(\w+)\]?\s+\[?(\w+(?:\([^)]+\))?)\]?\s*(NOT\s+NULL|NULL)?\s*(?:DEFAULT\s+([^\s,]+))?", 
                    RegexOptions.IgnoreCase);

                if (!match.Success)
                {
                    // Try simpler pattern
                    match = Regex.Match(columnDef, 
                        @"\[?(\w+)\]?\s+(\w+(?:\([^)]+\))?)", 
                        RegexOptions.IgnoreCase);
                }

                if (match.Success)
                {
                    var column = new ColumnInfo
                    {
                        Name = match.Groups[1].Value,
                        Type = match.Groups[2].Value,
                        IsNullable = !columnDef.Contains("NOT NULL", StringComparison.OrdinalIgnoreCase),
                        IsPrimaryKey = columnDef.Contains("PRIMARY KEY", StringComparison.OrdinalIgnoreCase) ||
                                     columnDef.Contains("PRIMARY KEY CLUSTERED", StringComparison.OrdinalIgnoreCase)
                    };

                    // Extract DEFAULT value
                    var defaultMatch = Regex.Match(columnDef, @"DEFAULT\s+([^\s,]+)", RegexOptions.IgnoreCase);
                    if (defaultMatch.Success)
                    {
                        column.DefaultValue = defaultMatch.Groups[1].Value;
                    }

                    return column;
                }
            }
            catch
            {
                // Ignore parsing errors for individual columns
            }

            return null;
        }

        public static string FormatTableSchema(TableSchema schema)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== {schema.TableName} ===");
            sb.AppendLine($"File: {schema.FileName}");
            sb.AppendLine($"Rows: {schema.RowCount}");
            sb.AppendLine($"Columns: {schema.Columns.Count}");
            sb.AppendLine();
            
            if (schema.Columns.Any())
            {
                sb.AppendLine("Columns:");
                foreach (var col in schema.Columns)
                {
                    var nullable = col.IsNullable ? "NULL" : "NOT NULL";
                    var pk = col.IsPrimaryKey ? " [PK]" : "";
                    var defaultValue = col.DefaultValue != null ? $" DEFAULT {col.DefaultValue}" : "";
                    sb.AppendLine($"  • {col.Name}: {col.Type} {nullable}{defaultValue}{pk}");
                }
            }
            else
            {
                sb.AppendLine("(Could not parse columns)");
            }

            return sb.ToString();
        }
    }
}

