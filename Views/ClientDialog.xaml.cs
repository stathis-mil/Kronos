using System.Windows;
using System.Windows.Controls;
using Kronos.Models;
using Kronos.Services;

namespace Kronos.Views
{
    public partial class ClientDialog : Window
    {
        public Client Client { get; set; }
        public new string Title { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;

        public ClientDialog(Client? client = null)
        {
            InitializeComponent();
            DataContext = this;

            if (client != null)
            {
                // Αντιγράφουμε όλα τα πεδία του πελάτη
                Client = new Client
                {
                    Id = client.Id,
                    Name = client.Name ?? string.Empty,
                    AFM = client.AFM ?? string.Empty,
                    Email = client.Email,
                    Phone = client.Phone,
                    Phone2 = client.Phone2,
                    Cellphone = client.Cellphone,
                    JobAddress = client.JobAddress,
                    JobCity = client.JobCity,
                    JobPostcode = client.JobPostcode,
                    HomeAddress = client.HomeAddress,
                    HomeCity = client.HomeCity,
                    HomePostcode = client.HomePostcode,
                    Address = client.Address,
                    DOY = client.DOY,
                    Job = client.Job,
                    AMKA = client.AMKA,
                    IBAN = client.IBAN,
                    Bank = client.Bank,
                    TaxisUsername = client.TaxisUsername,
                    TaxisPassword = client.TaxisPassword,
                    IntrastatUsername = client.IntrastatUsername,
                    IntrastatPassword = client.IntrastatPassword,
                    EstateUsername = client.EstateUsername,
                    EstatePassword = client.EstatePassword,
                    OAEEUsername = client.OAEEUsername,
                    OAEEPassword = client.OAEEPassword,
                    OAEDUsername = client.OAEDUsername,
                    OAEDPassword = client.OAEDPassword,
                    GEMHUsername = client.GEMHUsername,
                    GEMHPassword = client.GEMHPassword,
                    CloudUsername = client.CloudUsername,
                    KEAOUsername = client.KEAOUsername,
                    KEAOPassword = client.KEAOPassword,
                    Notes = client.Notes,
                    CreatedAt = client.CreatedAt
                };
                Title = "Επεξεργασία Πελάτη";
            }
            else
            {
                Client = new Client();
                Title = "Προσθήκη Πελάτη";
            }
            
            base.Title = Title;
            
            // Load passwords into PasswordBoxes if editing existing client
            if (client != null)
            {
                TaxisPasswordBox.Password = Client.TaxisPassword ?? string.Empty;
                TaxisPasswordTextBox.Text = Client.TaxisPassword ?? string.Empty;
                IntrastatPasswordBox.Password = Client.IntrastatPassword ?? string.Empty;
                IntrastatPasswordTextBox.Text = Client.IntrastatPassword ?? string.Empty;
                EstatePasswordBox.Password = Client.EstatePassword ?? string.Empty;
                EstatePasswordTextBox.Text = Client.EstatePassword ?? string.Empty;
                OAEEPasswordBox.Password = Client.OAEEPassword ?? string.Empty;
                OAEEPasswordTextBox.Text = Client.OAEEPassword ?? string.Empty;
                OAEDPasswordBox.Password = Client.OAEDPassword ?? string.Empty;
                OAEDPasswordTextBox.Text = Client.OAEDPassword ?? string.Empty;
                GEMHPasswordBox.Password = Client.GEMHPassword ?? string.Empty;
                GEMHPasswordTextBox.Text = Client.GEMHPassword ?? string.Empty;
                KEAOPasswordBox.Password = Client.KEAOPassword ?? string.Empty;
                KEAOPasswordTextBox.Text = Client.KEAOPassword ?? string.Empty;
            }
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (sender is PasswordBox passwordBox && passwordBox.Tag is string propertyName)
            {
                switch (propertyName)
                {
                    case "TaxisPassword":
                        Client.TaxisPassword = passwordBox.Password;
                        // Sync with TextBox if visible
                        if (TaxisShowPasswordCheckBox.IsChecked == true)
                        {
                            TaxisPasswordTextBox.Text = passwordBox.Password;
                        }
                        break;
                    case "IntrastatPassword":
                        Client.IntrastatPassword = passwordBox.Password;
                        if (IntrastatShowPasswordCheckBox.IsChecked == true)
                        {
                            IntrastatPasswordTextBox.Text = passwordBox.Password;
                        }
                        break;
                    case "EstatePassword":
                        Client.EstatePassword = passwordBox.Password;
                        if (EstateShowPasswordCheckBox.IsChecked == true)
                        {
                            EstatePasswordTextBox.Text = passwordBox.Password;
                        }
                        break;
                    case "OAEEPassword":
                        Client.OAEEPassword = passwordBox.Password;
                        if (OAEEShowPasswordCheckBox.IsChecked == true)
                        {
                            OAEEPasswordTextBox.Text = passwordBox.Password;
                        }
                        break;
                    case "OAEDPassword":
                        Client.OAEDPassword = passwordBox.Password;
                        if (OAEDShowPasswordCheckBox.IsChecked == true)
                        {
                            OAEDPasswordTextBox.Text = passwordBox.Password;
                        }
                        break;
                    case "GEMHPassword":
                        Client.GEMHPassword = passwordBox.Password;
                        if (GEMHShowPasswordCheckBox.IsChecked == true)
                        {
                            GEMHPasswordTextBox.Text = passwordBox.Password;
                        }
                        break;
                    case "KEAOPassword":
                        Client.KEAOPassword = passwordBox.Password;
                        if (KEAOShowPasswordCheckBox.IsChecked == true)
                        {
                            KEAOPasswordTextBox.Text = passwordBox.Password;
                        }
                        break;
                }
            }
        }

        private void ShowPassword_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox checkBox)
            {
                // Sync TextBox with PasswordBox when showing
                switch (checkBox.Name)
                {
                    case "TaxisShowPasswordCheckBox":
                        TaxisPasswordTextBox.Text = TaxisPasswordBox.Password;
                        break;
                    case "IntrastatShowPasswordCheckBox":
                        IntrastatPasswordTextBox.Text = IntrastatPasswordBox.Password;
                        break;
                    case "EstateShowPasswordCheckBox":
                        EstatePasswordTextBox.Text = EstatePasswordBox.Password;
                        break;
                    case "OAEEShowPasswordCheckBox":
                        OAEEPasswordTextBox.Text = OAEEPasswordBox.Password;
                        break;
                    case "OAEDShowPasswordCheckBox":
                        OAEDPasswordTextBox.Text = OAEDPasswordBox.Password;
                        break;
                    case "GEMHShowPasswordCheckBox":
                        GEMHPasswordTextBox.Text = GEMHPasswordBox.Password;
                        break;
                    case "KEAOShowPasswordCheckBox":
                        KEAOPasswordTextBox.Text = KEAOPasswordBox.Password;
                        break;
                }
            }
        }

        private void PasswordTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox && textBox.Tag is string propertyName)
            {
                // Update Client property when TextBox changes
                switch (propertyName)
                {
                    case "TaxisPassword":
                        Client.TaxisPassword = textBox.Text;
                        break;
                    case "IntrastatPassword":
                        Client.IntrastatPassword = textBox.Text;
                        break;
                    case "EstatePassword":
                        Client.EstatePassword = textBox.Text;
                        break;
                    case "OAEEPassword":
                        Client.OAEEPassword = textBox.Text;
                        break;
                    case "OAEDPassword":
                        Client.OAEDPassword = textBox.Text;
                        break;
                    case "GEMHPassword":
                        Client.GEMHPassword = textBox.Text;
                        break;
                    case "KEAOPassword":
                        Client.KEAOPassword = textBox.Text;
                        break;
                }
            }
        }

        private void ShowPassword_Unchecked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox checkBox)
            {
                // Sync PasswordBox with TextBox when hiding
                switch (checkBox.Name)
                {
                    case "TaxisShowPasswordCheckBox":
                        TaxisPasswordBox.Password = TaxisPasswordTextBox.Text;
                        Client.TaxisPassword = TaxisPasswordTextBox.Text;
                        break;
                    case "IntrastatShowPasswordCheckBox":
                        IntrastatPasswordBox.Password = IntrastatPasswordTextBox.Text;
                        Client.IntrastatPassword = IntrastatPasswordTextBox.Text;
                        break;
                    case "EstateShowPasswordCheckBox":
                        EstatePasswordBox.Password = EstatePasswordTextBox.Text;
                        Client.EstatePassword = EstatePasswordTextBox.Text;
                        break;
                    case "OAEEShowPasswordCheckBox":
                        OAEEPasswordBox.Password = OAEEPasswordTextBox.Text;
                        Client.OAEEPassword = OAEEPasswordTextBox.Text;
                        break;
                    case "OAEDShowPasswordCheckBox":
                        OAEDPasswordBox.Password = OAEDPasswordTextBox.Text;
                        Client.OAEDPassword = OAEDPasswordTextBox.Text;
                        break;
                    case "GEMHShowPasswordCheckBox":
                        GEMHPasswordBox.Password = GEMHPasswordTextBox.Text;
                        Client.GEMHPassword = GEMHPasswordTextBox.Text;
                        break;
                    case "KEAOShowPasswordCheckBox":
                        KEAOPasswordBox.Password = KEAOPasswordTextBox.Text;
                        Client.KEAOPassword = KEAOPasswordTextBox.Text;
                        break;
                }
            }
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Client.Name))
            {
                ErrorMessage = "Το όνομα είναι υποχρεωτικό";
                OnPropertyChanged(nameof(ErrorMessage));
                return;
            }

            if (string.IsNullOrWhiteSpace(Client.AFM))
            {
                ErrorMessage = "Ο ΑΦΜ είναι υποχρεωτικός";
                OnPropertyChanged(nameof(ErrorMessage));
                return;
            }

            // Validate AFM format
            if (!ValidationHelper.IsValidAFM(Client.AFM))
            {
                ErrorMessage = "Ο ΑΦΜ πρέπει να αποτελείται από 9 ψηφία";
                OnPropertyChanged(nameof(ErrorMessage));
                return;
            }

            // Validate Email if provided
            if (!string.IsNullOrWhiteSpace(Client.Email) && !ValidationHelper.IsValidEmail(Client.Email))
            {
                ErrorMessage = "Μη έγκυρη διεύθυνση email";
                OnPropertyChanged(nameof(ErrorMessage));
                return;
            }

            // Validate Phone if provided
            if (!string.IsNullOrWhiteSpace(Client.Phone) && !ValidationHelper.IsValidPhone(Client.Phone))
            {
                ErrorMessage = "Μη έγκυρος τηλεφωνικός αριθμός";
                OnPropertyChanged(nameof(ErrorMessage));
                return;
            }

            // Validate Phone2 if provided
            if (!string.IsNullOrWhiteSpace(Client.Phone2) && !ValidationHelper.IsValidPhone(Client.Phone2))
            {
                ErrorMessage = "Μη έγκυρος δεύτερος τηλεφωνικός αριθμός";
                OnPropertyChanged(nameof(ErrorMessage));
                return;
            }

            // Validate Cellphone if provided
            if (!string.IsNullOrWhiteSpace(Client.Cellphone) && !ValidationHelper.IsValidPhone(Client.Cellphone))
            {
                ErrorMessage = "Μη έγκυρος αριθμός κινητού";
                OnPropertyChanged(nameof(ErrorMessage));
                return;
            }

            // Validate IBAN if provided
            if (!string.IsNullOrWhiteSpace(Client.IBAN) && !ValidationHelper.IsValidIBAN(Client.IBAN))
            {
                ErrorMessage = "Μη έγκυρο IBAN (πρέπει να ξεκινάει με GR και να έχει 27 χαρακτήρες)";
                OnPropertyChanged(nameof(ErrorMessage));
                return;
            }

            bool success;
            if (Client.Id > 0)
            {
                success = ClientService.UpdateClient(Client);
            }
            else
            {
                success = ClientService.CreateClient(Client);
            }

            if (success)
            {
                DialogResult = true;
                Close();
            }
            else
            {
                ErrorMessage = "Σφάλμα κατά την αποθήκευση. Ελέγξτε ότι ο ΑΦΜ δεν είναι ήδη καταχωρημένος.";
                OnPropertyChanged(nameof(ErrorMessage));
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}

