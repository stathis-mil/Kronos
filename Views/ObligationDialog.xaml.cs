using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Kronos.Models;
using Kronos.Services;

namespace Kronos.Views
{
    public partial class ObligationDialog : Window
    {
        public Obligation Obligation { get; set; }
        public List<Client> Clients { get; set; } = new();
        public string[] Categories { get; } = { "ΦΠΑ", "Ε3", "ΦΜΥ", "Άλλο" };
        public string[] Statuses { get; } = { "pending", "completed" };
        public new string Title { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;

        public ObligationDialog(Obligation? obligation = null)
        {
            InitializeComponent();
            DataContext = this;

            Clients = ClientService.GetAllClients();

            if (obligation != null)
            {
                Obligation = new Obligation
                {
                    Id = obligation.Id,
                    ClientId = obligation.ClientId,
                    Title = obligation.Title,
                    Category = obligation.Category,
                    DueDate = obligation.DueDate,
                    Status = obligation.Status,
                    Notes = obligation.Notes
                };
                Title = "Επεξεργασία Υποχρέωσης";
            }
            else
            {
                Obligation = new Obligation
                {
                    Category = "Άλλο",
                    Status = "pending",
                    DueDate = DateTime.Now
                };
                Title = "Προσθήκη Υποχρέωσης";
            }
            
            base.Title = Title;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            ErrorMessage = string.Empty;

            if (Obligation.ClientId <= 0)
            {
                ErrorMessage = "Επιλέξτε πελάτη";
                return;
            }

            if (string.IsNullOrWhiteSpace(Obligation.Title))
            {
                ErrorMessage = "Ο τίτλος είναι υποχρεωτικός";
                return;
            }

            bool success;
            if (Obligation.Id > 0)
            {
                success = ObligationsService.UpdateObligation(Obligation);
            }
            else
            {
                success = ObligationsService.CreateObligation(Obligation);
            }

            if (success)
            {
                DialogResult = true;
                Close();
            }
            else
            {
                ErrorMessage = "Σφάλμα κατά την αποθήκευση";
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}

