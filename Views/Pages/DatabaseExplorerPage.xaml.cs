using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Kronos.Services;

namespace Kronos.Views.Pages
{
    public partial class DatabaseExplorerPage : Page
    {
        public List<DatabaseExplorerService.TableInfo> Tables { get; set; } = new();

        private DatabaseExplorerService.TableInfo? _currentTable;
        private int _pageIndex;
        private int _pageSize = 1000;

        public DatabaseExplorerPage()
        {
            InitializeComponent();
            DataContext = this;
            LoadTables();
        }

        private void LoadTables()
        {
            try
            {
                Tables = DatabaseExplorerService.GetAllTables();
                TablesList.ItemsSource = null;
                TablesList.ItemsSource = Tables;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error loading tables in DatabaseExplorer");
                MessageBox.Show($"Σφάλμα φόρτωσης πινάκων: {ex.Message}",
                    "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void TablesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TablesList.SelectedItem is not DatabaseExplorerService.TableInfo tableInfo) return;
            _currentTable = tableInfo;
            _pageIndex = 0;
            await LoadCurrentPageAsync();
        }

        private async Task LoadCurrentPageAsync()
        {
            if (_currentTable == null) return;

            try
            {
                LoadingOverlay.Visibility = Visibility.Visible;

                SelectedTableName.Text = $"📊 {_currentTable.Name}";

                var tableName = _currentTable.Name;
                var pageSize = _pageSize;
                var pageIndex = _pageIndex;

                // Μεταφέρουμε το query σε background thread ώστε να παραμείνει το UI responsive
                // — ιδίως σε πίνακες με εκατοντάδες χιλιάδες rows (π.χ. Tax/parties dump).
                var dataTable = await Task.Run(() =>
                    DatabaseExplorerService.GetTableData(tableName,
                        limit: pageSize, offset: pageIndex * pageSize));

                TableDataGrid.ItemsSource = dataTable.DefaultView;

                var totalRows = _currentTable.RowCount;
                var totalPages = Math.Max(1, (int)Math.Ceiling(totalRows / (double)pageSize));
                var displayedPage = pageIndex + 1;

                SelectedTableInfo.Text =
                    $"{totalRows:N0} γραμμές συνολικά • {_currentTable.Columns.Count} στήλες";
                PageStatusLabel.Text =
                    $"Σελίδα {displayedPage} από {totalPages}  •  Εγγραφές {pageIndex * pageSize + 1:N0}–{Math.Min((pageIndex + 1) * pageSize, totalRows):N0}";
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error loading page {Page} of {Table}", _pageIndex, _currentTable?.Name);
                MessageBox.Show($"Σφάλμα φόρτωσης δεδομένων: {ex.Message}",
                    "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private async void PageSizeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PageSizeCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out var size))
            {
                _pageSize = size;
                _pageIndex = 0;
                if (_currentTable != null)
                {
                    await LoadCurrentPageAsync();
                }
            }
        }

        private async void FirstPage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTable == null || _pageIndex == 0) return;
            _pageIndex = 0;
            await LoadCurrentPageAsync();
        }

        private async void PrevPage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTable == null || _pageIndex == 0) return;
            _pageIndex--;
            await LoadCurrentPageAsync();
        }

        private async void NextPage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTable == null) return;
            var totalPages = Math.Max(1, (int)Math.Ceiling(_currentTable.RowCount / (double)_pageSize));
            if (_pageIndex + 1 >= totalPages) return;
            _pageIndex++;
            await LoadCurrentPageAsync();
        }

        private async void LastPage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTable == null) return;
            var totalPages = Math.Max(1, (int)Math.Ceiling(_currentTable.RowCount / (double)_pageSize));
            if (_pageIndex == totalPages - 1) return;
            _pageIndex = totalPages - 1;
            await LoadCurrentPageAsync();
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            LoadTables();
        }
    }
}
