using System.Collections.Generic;
using System.Windows;
using Kronos.Models;
using Kronos.Services;

namespace Kronos.Views
{
    public partial class DocumentUploadDialog : Window
    {
        public int SelectedClientId { get; set; }
        public string Description { get; set; } = string.Empty;
        public List<Client> Clients { get; set; } = new();
        public string ErrorMessage { get; set; } = string.Empty;

        public DocumentUploadDialog()
        {
            InitializeComponent();
            DataContext = this;
            Clients = ClientService.GetAllClients();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            ErrorMessage = string.Empty;

            if (SelectedClientId <= 0)
            {
                ErrorMessage = "Επιλέξτε πελάτη";
                return;
            }

            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}

