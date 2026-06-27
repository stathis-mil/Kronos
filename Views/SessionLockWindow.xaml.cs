using System.Windows;
using System.Windows.Input;
using Kronos;
using Kronos.Services.Abstractions;

namespace Kronos.Views
{
    public partial class SessionLockWindow
    {
        public SessionLockWindow()
        {
            InitializeComponent();
        }

        private void PasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
        {
            ErrorText.Visibility = Visibility.Collapsed;
        }

        private void PasswordBox_OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) TryUnlock();
        }

        private void Unlock_Click(object sender, RoutedEventArgs e) => TryUnlock();

        private void TryUnlock()
        {
            var pass = PasswordBox.Password ?? string.Empty;
            var auth = App.GetService<IAuthService>();
            if (auth.VerifyCurrentUserPassword(pass))
            {
                DialogResult = true;
                Close();
                return;
            }
            ErrorText.Text = "Λάθος κωδικός.";
            ErrorText.Visibility = Visibility.Visible;
        }
    }
}
