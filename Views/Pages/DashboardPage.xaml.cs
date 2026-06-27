using System;
using System.Windows.Controls;
using Kronos.Services;
using Kronos.ViewModels;

namespace Kronos.Views.Pages
{
    public partial class DashboardPage : Page
    {
        public DashboardPage()
        {
            InitializeComponent();
            try
            {
                DataContext = App.GetService<DashboardViewModel>();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error initializing DashboardPage");
                System.Windows.MessageBox.Show(
                    $"Σφάλμα κατά τη φόρτωση του dashboard:\n{ex.Message}",
                    "Σφάλμα",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }
    }
}
