using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Kronos.Services;
using Kronos.ViewModels;

namespace Kronos.Views.Pages
{
    public partial class SettingsPage : Page
    {
        public SettingsPage()
        {
            InitializeComponent();
            try
            {
                DataContext = App.GetService<SettingsViewModel>();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error setting SettingsViewModel DataContext");
            }
            CheckMigrationStatus();
        }

        private void CheckMigrationStatus()
        {
            try
            {
                var clientsCount = ClientService.GetAllClients().Count;
                var taxFolderPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Tax");
                if (System.IO.Directory.Exists(AppDomain.CurrentDomain.BaseDirectory) && 
                    !taxFolderPath.Contains("bin"))
                {
                    taxFolderPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tax");
                }
                
                var partyFileExists = System.IO.File.Exists(System.IO.Path.Combine(taxFolderPath, "dbo.PARTY.Table.sql"));
                
                if (clientsCount == 0 && partyFileExists)
                {
                    var result = MessageBox.Show(
                        $"Δεν βρέθηκαν πελάτες στη βάση δεδομένων.\n\n" +
                        $"Βρέθηκε το αρχείο dbo.PARTY.Table.sql στον φάκελο Tax.\n\n" +
                        $"Θέλετε να τρέξετε τη migration τώρα για να μεταφερθούν τα δεδομένα;",
                        "Migration Απαιτείται",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        StartMigration_Click(null!, null!);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error checking migration status: {ex.Message}");
            }
        }

        private void ExportJson_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "JSON files (*.json)|*.json",
                FileName = $"backup_{System.DateTime.Now:yyyyMMdd_HHmmss}.json"
            };

            if (dialog.ShowDialog() == true)
            {
                if (BackupService.ExportToJson(dialog.FileName))
                {
                    MessageBox.Show("Το backup ολοκληρώθηκε επιτυχώς!", "Επιτυχία", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Σφάλμα κατά το export", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ExportZip_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "ZIP files (*.zip)|*.zip",
                FileName = $"backup_{System.DateTime.Now:yyyyMMdd_HHmmss}.zip"
            };

            if (dialog.ShowDialog() == true)
            {
                if (BackupService.ExportToZip(dialog.FileName))
                {
                    MessageBox.Show("Το backup ολοκληρώθηκε επιτυχώς!", "Επιτυχία", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Σφάλμα κατά το export", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ImportJson_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "JSON files (*.json)|*.json"
            };

            if (dialog.ShowDialog() == true)
            {
                var result = MessageBox.Show(
                    "Είστε σίγουροι ότι θέλετε να εισάγετε δεδομένα από το backup; Αυτό μπορεί να αντικαταστήσει υπάρχοντα δεδομένα.",
                    "Επιβεβαίωση",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    if (BackupService.ImportFromJson(dialog.FileName))
                    {
                        MessageBox.Show("Το import ολοκληρώθηκε επιτυχώς!", "Επιτυχία", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show("Σφάλμα κατά το import", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void ImportZip_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "ZIP files (*.zip)|*.zip"
            };

            if (dialog.ShowDialog() != true) return;

            var confirm = MessageBox.Show(
                "Η επαναφορά από ZIP αντικαθιστά ολόκληρη τη βάση (taxsystem.db) και το φάκελο Documents.\n\n" +
                "Με την επιτυχή ολοκλήρωση, κλείστε τελείως την Kronos και ξανατρέξτε την, ώστε να ξαναφορτωθούν όλα τα δεδομένα.\n\n" +
                "Να συνεχιστεί;",
                "Επαναφορά ZIP",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            if (BackupService.ImportFromZip(dialog.FileName))
            {
                MessageBox.Show(
                    "Η επαναφορά ολοκληρώθηκε.\n\nΚλείστε τώρα την εφαρμογή και ξανατρέξτε την Kronos (πλήρες κλείσιμο, όχι μόνο αυτό το παράθυρο).",
                    "Επιτυχία",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("Σφάλμα κατά την επαναφορά ZIP (λείπει taxsystem.db στο αρχείο ή άλλο σφάλμα).", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StartMigration_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Αυτή η διαδικασία θα μεταφέρει δεδομένα από τα SQL files στον φάκελο Tax στη νέα βάση δεδομένων.\n\n" +
                "Προειδοποίηση: Αυτή η λειτουργία μπορεί να πάρει αρκετό χρόνο αν υπάρχουν πολλά δεδομένα.\n\n" +
                "Θέλετε να συνεχίσετε;",
                "Επιβεβαίωση Migration",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    var migrationResult = MigrationService.MigrateAll();

                    var message = "Migration ολοκληρώθηκε!\n\n";
                    message += $"Χρήστες: {migrationResult.UsersMigrated}\n";
                    message += $"Πελάτες: {migrationResult.ClientsMigrated}\n";
                    message += $"Υποχρεώσεις: {migrationResult.ObligationsMigrated}\n";
                    message += $"Έγγραφα: {migrationResult.DocumentsMigrated}\n\n";

                    if (migrationResult.Messages.Any())
                    {
                        message += "Μηνύματα:\n" + string.Join("\n", migrationResult.Messages) + "\n\n";
                    }

                    if (migrationResult.Errors.Any())
                    {
                        message += "Σφάλματα:\n" + string.Join("\n", migrationResult.Errors);
                    }

                    MessageBox.Show(message, 
                        migrationResult.Success ? "Επιτυχία" : "Προειδοποίηση", 
                        MessageBoxButton.OK, 
                        migrationResult.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Σφάλμα κατά τη migration:\n{ex.Message}", 
                        "Σφάλμα", 
                        MessageBoxButton.OK, 
                        MessageBoxImage.Error);
                }
            }
        }

        private void CompareTables_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = TableComparisonService.CompareTables();
                
                var message = "Σύγκριση Πινάκων\n\n";
                message += $"Πίνακες στο Tax: {result.TaxTables.Count}\n";
                message += $"Πίνακες στη βάση μας: {result.OurTables.Count}\n";
                message += $"Ταιριάζουν: {result.MatchedTables.Count}\n\n";
                
                if (result.MatchedTables.Any())
                {
                    message += "=== Πίνακες που υπάρχουν και στα δύο ===\n";
                    foreach (var table in result.MatchedTables)
                    {
                        message += $"  ✓ {table}\n";
                    }
                    message += "\n";
                }
                
                if (result.OnlyInTax.Any())
                {
                    message += $"=== Πίνακες μόνο στο Tax ({result.OnlyInTax.Count}) ===\n";
                    foreach (var table in result.OnlyInTax.Take(20))
                    {
                        message += $"  • {table}\n";
                    }
                    if (result.OnlyInTax.Count > 20)
                    {
                        message += $"  ... και {result.OnlyInTax.Count - 20} ακόμα\n";
                    }
                    message += "\n";
                }
                
                if (result.OnlyInOurDb.Any())
                {
                    message += $"=== Πίνακες μόνο στη βάση μας ({result.OnlyInOurDb.Count}) ===\n";
                    foreach (var table in result.OnlyInOurDb)
                    {
                        message += $"  • {table}\n";
                    }
                    message += "\n";
                }
                
                // Show table mappings
                if (result.TableMappings.Any())
                {
                    message += "=== Αντιστοιχίες Πινάκων (Tax → Βάση μας) ===\n";
                    foreach (var mapping in result.TableMappings)
                    {
                        var taxExists = result.TaxTables.Contains(mapping.Key, StringComparer.OrdinalIgnoreCase);
                        var ourExists = result.OurTables.Contains(mapping.Value, StringComparer.OrdinalIgnoreCase);
                        var status = taxExists && ourExists ? "✓" : taxExists ? "⚠" : "✗";
                        message += $"  {status} {mapping.Key} → {mapping.Value}\n";
                    }
                    message += "\n";
                }
                
                // Show in a scrollable message box
                var window = new Window
                {
                    Title = "Σύγκριση Πινάκων",
                    Width = 600,
                    Height = 500,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Background = System.Windows.Media.Brushes.Black,
                    Foreground = System.Windows.Media.Brushes.White
                };
                
                var scrollViewer = new System.Windows.Controls.ScrollViewer
                {
                    VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto
                };
                
                var textBlock = new System.Windows.Controls.TextBlock
                {
                    Text = message,
                    FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                    FontSize = 12,
                    Margin = new Thickness(15),
                    TextWrapping = TextWrapping.Wrap
                };
                
                scrollViewer.Content = textBlock;
                window.Content = scrollViewer;
                
                window.ShowDialog();
            }
            catch (Exception ex)
            {
                    MessageBox.Show($"Σφάλμα κατά τη σύγκριση:\n{ex.Message}", 
                    "Σφάλμα", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Error);
            }
        }

        private void CompareClients_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var report = ComparisonService.CompareClientsWithParty();
                
                // Show in a scrollable message box
                var window = new Window
                {
                    Title = "Σύγκριση Clients vs PARTY",
                    Width = 800,
                    Height = 600,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Background = System.Windows.Media.Brushes.Black,
                    Foreground = System.Windows.Media.Brushes.White
                };
                
                var scrollViewer = new System.Windows.Controls.ScrollViewer
                {
                    VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto
                };
                
                var textBlock = new System.Windows.Controls.TextBlock
                {
                    Text = report,
                    FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                    FontSize = 12,
                    Margin = new Thickness(15),
                    TextWrapping = TextWrapping.Wrap
                };
                
                scrollViewer.Content = textBlock;
                window.Content = scrollViewer;
                
                window.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Σφάλμα κατά τη σύγκριση: {ex.Message}", 
                    "Σφάλμα", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Error);
            }
        }

        private void BrowseTables_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var schemas = TableSchemaService.GetAllTableSchemas();
                
                if (!schemas.Any())
                {
                    MessageBox.Show("Δεν βρέθηκαν πίνακες στο φάκελο Tax.", 
                        "Προειδοποίηση", 
                        MessageBoxButton.OK, 
                        MessageBoxImage.Warning);
                    return;
                }

                // Create a window to browse tables
                var window = new Window
                {
                    Title = $"Επισκόπηση Πινάκων ({schemas.Count} συνολικά)",
                    Width = 1000,
                    Height = 700,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Background = System.Windows.Media.Brushes.Black
                };

                var grid = new Grid();
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) });
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) });
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

                // Search box
                var searchBox = new TextBox
                {
                    Margin = new Thickness(10),
                    Padding = new Thickness(5),
                    FontSize = 14,
                    Background = System.Windows.Media.Brushes.DarkGray,
                    Foreground = System.Windows.Media.Brushes.White,
                    BorderBrush = System.Windows.Media.Brushes.Gray
                };
                searchBox.SetValue(Grid.RowProperty, 0);
                grid.Children.Add(searchBox);

                // Action buttons
                var buttonPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(10, 5, 10, 10),
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                buttonPanel.SetValue(Grid.RowProperty, 1);
                
                var importSelectedBtn = new Button
                {
                    Content = "Import Επιλεγμένους",
                    Background = System.Windows.Media.Brushes.Green,
                    Foreground = System.Windows.Media.Brushes.White,
                    Padding = new Thickness(15, 8, 15, 8),
                    Margin = new Thickness(0, 0, 10, 0),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                
                var importAllBtn = new Button
                {
                    Content = "Import Όλους",
                    Background = System.Windows.Media.Brushes.Orange,
                    Foreground = System.Windows.Media.Brushes.White,
                    Padding = new Thickness(15, 8, 15, 8),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                
                buttonPanel.Children.Add(importSelectedBtn);
                buttonPanel.Children.Add(importAllBtn);
                grid.Children.Add(buttonPanel);

                // Split view: List on left, details on right
                var splitGrid = new Grid();
                splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
                splitGrid.SetValue(Grid.RowProperty, 2);
                grid.Children.Add(splitGrid);

                // List of tables with checkboxes
                var listBox = new ListBox
                {
                    Margin = new Thickness(10, 5, 5, 10),
                    Background = System.Windows.Media.Brushes.DarkGray,
                    Foreground = System.Windows.Media.Brushes.White,
                    BorderBrush = System.Windows.Media.Brushes.Gray,
                    FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                    FontSize = 12,
                    SelectionMode = SelectionMode.Extended
                };
                listBox.SetValue(Grid.ColumnProperty, 0);
                splitGrid.Children.Add(listBox);

                // Details panel
                var detailsBox = new TextBox
                {
                    Margin = new Thickness(5, 5, 10, 10),
                    Background = System.Windows.Media.Brushes.DarkGray,
                    Foreground = System.Windows.Media.Brushes.White,
                    BorderBrush = System.Windows.Media.Brushes.Gray,
                    FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                    FontSize = 11,
                    IsReadOnly = true,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    TextWrapping = TextWrapping.NoWrap
                };
                detailsBox.SetValue(Grid.ColumnProperty, 1);
                splitGrid.Children.Add(detailsBox);

                // Store schema mapping
                var schemaMap = new Dictionary<string, TableSchemaService.TableSchema>();
                
                // Populate list with checkboxes
                Action refreshList = () =>
                {
                    var filter = searchBox.Text.ToLower();
                    listBox.Items.Clear();
                    
                    foreach (var schema in schemas)
                    {
                        if (string.IsNullOrWhiteSpace(filter) || 
                            schema.TableName.ToLower().Contains(filter) ||
                            schema.Columns.Any(c => c.Name.ToLower().Contains(filter)))
                        {
                            var checkBox = new CheckBox
                            {
                                Content = $"{schema.TableName} ({schema.Columns.Count} cols, {schema.RowCount} rows)",
                                Foreground = System.Windows.Media.Brushes.White,
                                FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                                FontSize = 12,
                                Margin = new Thickness(2)
                            };
                            
                            var contentStr = checkBox.Content?.ToString() ?? string.Empty;
                            if (!string.IsNullOrEmpty(contentStr))
                            {
                                schemaMap[contentStr] = schema;
                            }
                            listBox.Items.Add(checkBox);
                        }
                    }
                };
                
                refreshList();

                // Filter on search
                searchBox.TextChanged += (s, args) => refreshList();

                // Show details on selection
                listBox.SelectionChanged += (s, args) =>
                {
                    if (listBox.SelectedItem is CheckBox checkBox)
                    {
                        var content = checkBox.Content?.ToString();
                        if (!string.IsNullOrEmpty(content) && schemaMap.ContainsKey(content))
                        {
                            var schema = schemaMap[content];
                            detailsBox.Text = TableSchemaService.FormatTableSchema(schema);
                        }
                    }
                };

                // Import selected tables
                importSelectedBtn.Click += (s, args) =>
                {
                    var selectedSchemas = new List<TableSchemaService.TableSchema>();
                    foreach (CheckBox item in listBox.Items)
                    {
                        if (item.IsChecked == true)
                        {
                            var content = item.Content?.ToString();
                            if (content != null && schemaMap.ContainsKey(content))
                            {
                                selectedSchemas.Add(schemaMap[content]);
                            }
                        }
                    }

                    if (!selectedSchemas.Any())
                    {
                        MessageBox.Show("Παρακαλώ επιλέξτε τουλάχιστον έναν πίνακα για import.", 
                            "Προειδοποίηση", 
                            MessageBoxButton.OK, 
                            MessageBoxImage.Warning);
                        return;
                    }

                    var result = MessageBox.Show(
                        $"Θέλετε να προσθέσετε {selectedSchemas.Count} πίνακες στη βάση δεδομένων;\n\n" +
                        "Αυτή η λειτουργία θα δημιουργήσει τους πίνακες με το schema τους.\n\n" +
                        "Συνέχεια;",
                        "Επιβεβαίωση Import",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        ImportTables(selectedSchemas, window);
                    }
                };

                // Import all tables
                importAllBtn.Click += (s, args) =>
                {
                    var result = MessageBox.Show(
                        $"Θέλετε να προσθέσετε όλους τους {schemas.Count} πίνακες στη βάση δεδομένων;\n\n" +
                        "Αυτή η λειτουργία θα δημιουργήσει τους πίνακες με το schema τους.\n\n" +
                        "Συνέχεια;",
                        "Επιβεβαίωση Import",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        ImportTables(schemas, window);
                    }
                };

                window.Content = grid;
                window.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Σφάλμα κατά την επισκόπηση πινάκων:\n{ex.Message}", 
                    "Σφάλμα", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Error);
            }
        }

        private void ImportTables(List<TableSchemaService.TableSchema> schemas, Window parentWindow)
        {
            try
            {
                var imported = 0;
                var errors = new List<string>();

                foreach (var schema in schemas)
                {
                    try
                    {
                        var result = CreateTableFromSchema(schema);
                        if (result.Success)
                        {
                            imported++;
                        }
                        else
                        {
                            errors.Add($"{schema.TableName}: {result.ErrorMessage}");
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{schema.TableName}: {ex.Message}");
                    }
                }

                var message = $"Import ολοκληρώθηκε!\n\n";
                message += $"Επιτυχημένα: {imported}/{schemas.Count}\n";
                
                if (errors.Any())
                {
                    message += $"\nΣφάλματα ({errors.Count}):\n";
                    foreach (var error in errors.Take(10))
                    {
                        message += $"  • {error}\n";
                    }
                    if (errors.Count > 10)
                    {
                        message += $"  ... και {errors.Count - 10} ακόμα\n";
                    }
                }

                MessageBox.Show(message,
                    imported == schemas.Count ? "Επιτυχία" : "Προειδοποίηση",
                    MessageBoxButton.OK,
                    imported == schemas.Count ? MessageBoxImage.Information : MessageBoxImage.Warning);

                // Close and reopen to refresh
                if (imported > 0)
                {
                    parentWindow.Close();
                    var dummySender = new Button();
                    var dummyArgs = new RoutedEventArgs();
                    BrowseTables_Click(dummySender, dummyArgs);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Σφάλμα κατά το import:\n{ex.Message}",
                    "Σφάλμα",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private (bool Success, string ErrorMessage) CreateTableFromSchema(TableSchemaService.TableSchema schema)
        {
            try
            {
                using var connection = new System.Data.SQLite.SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();

                // Check if table already exists - if it does, that's success, not an error
                var checkQuery = "SELECT name FROM sqlite_master WHERE type='table' AND name=@name";
                using (var checkCmd = new System.Data.SQLite.SQLiteCommand(checkQuery, connection))
                {
                    checkCmd.Parameters.AddWithValue("@name", schema.TableName);
                    var exists = checkCmd.ExecuteScalar() != null;
                    if (exists)
                    {
                        return (true, string.Empty); // Table exists = success
                    }
                }

                // Check if we have columns
                if (!schema.Columns.Any())
                {
                    return (false, "Δεν βρέθηκαν columns");
                }

                // Build CREATE TABLE statement
                var createTable = new StringBuilder();
                createTable.Append($"CREATE TABLE IF NOT EXISTS [{schema.TableName}] (\n");

                var columnDefs = new List<string>();
                var primaryKeyColumns = new List<string>();
                var processedColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                
                foreach (var col in schema.Columns)
                {
                    // Skip duplicate columns
                    if (processedColumns.Contains(col.Name))
                    {
                        System.Diagnostics.Debug.WriteLine($"Skipping duplicate column: {col.Name} in table {schema.TableName}");
                        continue;
                    }
                    processedColumns.Add(col.Name);
                    
                    var colDef = $"[{col.Name}] {MapSqlType(col.Type)}";
                    
                    if (!col.IsNullable)
                    {
                        colDef += " NOT NULL";
                    }
                    
                    if (col.IsPrimaryKey)
                    {
                        primaryKeyColumns.Add(col.Name);
                        // For single column PK, add inline (but don't add if we'll add composite PK later)
                        if (primaryKeyColumns.Count == 1 && schema.Columns.Count(c => c.IsPrimaryKey) == 1)
                        {
                            colDef += " PRIMARY KEY";
                        }
                    }
                    
                    if (col.DefaultValue != null && !col.DefaultValue.Equals("NULL", StringComparison.OrdinalIgnoreCase))
                    {
                        // Handle string defaults
                        if (col.DefaultValue.StartsWith("'") || col.DefaultValue.StartsWith("N'"))
                        {
                            colDef += $" DEFAULT {col.DefaultValue}";
                        }
                        else
                        {
                            colDef += $" DEFAULT {col.DefaultValue}";
                        }
                    }

                    columnDefs.Add(colDef);
                }

                createTable.Append(string.Join(",\n", columnDefs));
                
                // Add composite PRIMARY KEY if needed (only if not already added inline)
                if (primaryKeyColumns.Count > 1)
                {
                    createTable.Append($",\nPRIMARY KEY ({string.Join(", ", primaryKeyColumns.Select(c => $"[{c}]"))})");
                }
                else if (primaryKeyColumns.Count == 1)
                {
                    // Check if PRIMARY KEY was already added inline
                    var pkColumn = primaryKeyColumns[0];
                    var pkColumnDef = columnDefs.FirstOrDefault(c => c.Contains($"[{pkColumn}]") && c.Contains("PRIMARY KEY"));
                    if (pkColumnDef == null)
                    {
                        // Add PRIMARY KEY constraint if not already in column definition
                        createTable.Append($",\nPRIMARY KEY ([{pkColumn}])");
                    }
                }
                
                createTable.Append("\n)");

                var sql = createTable.ToString();
                System.Diagnostics.Debug.WriteLine($"Creating table {schema.TableName}:\n{sql}");

                using var command = new System.Data.SQLite.SQLiteCommand(sql, connection);
                command.ExecuteNonQuery();

                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                var errorMsg = ex.Message;
                System.Diagnostics.Debug.WriteLine($"Error creating table {schema.TableName}: {errorMsg}");
                return (false, errorMsg);
            }
        }

        private string MapSqlType(string sqlServerType)
        {
            // Map SQL Server types to SQLite types
            var type = sqlServerType.ToUpper();
            
            if (type.Contains("INT"))
                return "INTEGER";
            if (type.Contains("BIT"))
                return "INTEGER";
            if (type.Contains("DECIMAL") || type.Contains("NUMERIC") || type.Contains("FLOAT") || type.Contains("REAL") || type.Contains("MONEY"))
                return "REAL";
            if (type.Contains("DATE") || type.Contains("TIME"))
                return "DATETIME";
            if (type.Contains("BINARY") || type.Contains("VARBINARY") || type.Contains("IMAGE"))
                return "BLOB";
            
            // Default to TEXT for varchar, nvarchar, char, nchar, text, ntext, etc.
            return "TEXT";
        }
    }
}

