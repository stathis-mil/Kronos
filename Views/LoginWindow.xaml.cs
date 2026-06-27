using System;
using System.Windows;
using System.Windows.Input;
using Kronos.Services;
using Kronos.ViewModels;

namespace Kronos.Views
{
    public partial class LoginWindow : Window
    {
        private LoginViewModel _viewModel;

        public LoginWindow()
        {
            InitializeComponent();
            _viewModel = App.GetService<LoginViewModel>();
            DataContext = _viewModel;
        }

        private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                LoginButton_Click(sender, e);
            }
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _viewModel.Password = PasswordBox.Password;
                _viewModel.LoginCommand.Execute(null);
                PasswordBox.Password = string.Empty; // Clear password box
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error in LoginButton_Click");
                MessageBox.Show($"Σφάλμα κατά τη σύνδεση:\n{ex.Message}",
                    "Σφάλμα",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}

