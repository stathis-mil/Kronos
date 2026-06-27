using System.Windows;
using Kronos.Services;

namespace Kronos.Views
{
    public partial class ChangePasswordDialog : Window
    {
        /// <summary>
        /// Αν είναι true, ο χρήστης δεν μπορεί να κάνει Cancel — χρησιμοποιείται
        /// μετά από επιτυχές login όπου MustChangePassword = 1.
        /// </summary>
        public bool IsForced { get; set; }

        public ChangePasswordDialog(bool isForced = false, string? prefilledOldPassword = null)
        {
            InitializeComponent();
            IsForced = isForced;

            if (isForced)
            {
                CancelButton.Visibility = Visibility.Collapsed;
                SubtitleText.Text =
                    "Για λόγους ασφαλείας, πρέπει να αλλάξετε τον κωδικό σας πριν συνεχίσετε.";
            }

            if (!string.IsNullOrEmpty(prefilledOldPassword))
            {
                OldPasswordBox.Password = prefilledOldPassword;
                NewPasswordBox.Focus();
            }
            else
            {
                OldPasswordBox.Focus();
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            ErrorText.Visibility = Visibility.Collapsed;

            var oldPassword = OldPasswordBox.Password;
            var newPassword = NewPasswordBox.Password;
            var confirm = ConfirmPasswordBox.Password;

            if (newPassword != confirm)
            {
                ShowError("Η επιβεβαίωση δεν ταιριάζει με τον νέο κωδικό.");
                return;
            }

            if (!AuthService.ChangePassword(oldPassword, newPassword, out var error))
            {
                ShowError(error);
                return;
            }

            DialogResult = true;
            Close();
        }

        private void ShowError(string message)
        {
            ErrorText.Text = message;
            ErrorText.Visibility = Visibility.Visible;
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // Αν το dialog έκλεισε forced χωρίς επιτυχή αλλαγή, αποτρέπει closing
            // ΜΟΝΟ αν δεν έχει οριστεί DialogResult (δηλαδή με Alt+F4 ή ESC κ.λπ.).
            if (IsForced && DialogResult != true)
            {
                e.Cancel = true;
                ShowError("Η αλλαγή κωδικού είναι υποχρεωτική για να συνεχίσετε.");
            }
            base.OnClosing(e);
        }
    }
}
