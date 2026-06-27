using System;
using System.Windows.Controls;
using Kronos.Services;
using Kronos.ViewModels;

namespace Kronos.Views.Pages
{
    public partial class ReportsPage : Page
    {
        public ReportsPage()
        {
            InitializeComponent();
            try
            {
                DataContext = App.GetService<ReportsViewModel>();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error initializing ReportsPage");
                System.Windows.MessageBox.Show(
                    $"Σφάλμα κατά τη φόρτωση των αναφορών:\n{ex.Message}",
                    "Σφάλμα",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }
    }
}
