using System;
using System.Windows.Controls;
using Kronos.Services;
using Kronos.ViewModels;

namespace Kronos.Views.Pages
{
    public partial class ClientsPage : Page
    {
        public ClientsPage()
        {
            try
            {
                InitializeComponent();
                DataContext = App.GetService<ClientViewModel>();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error initializing ClientsPage");
                System.Windows.MessageBox.Show($"Σφάλμα κατά τη φόρτωση της σελίδας Πελάτες:\n{ex.Message}",
                    "Σφάλμα",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
                throw;
            }
        }
    }
}
