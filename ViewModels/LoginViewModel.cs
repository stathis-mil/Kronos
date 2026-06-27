using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Kronos.Models;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.Views;

namespace Kronos.ViewModels
{
    public class LoginViewModel : BaseViewModel
    {
        private readonly IAuthService _auth;
        private readonly IDialogService _dialog;
        private readonly IPermissionService? _permissions;
        private readonly ILocalizationService _loc;

        public LoginViewModel(IAuthService auth, IDialogService dialog,
            ILocalizationService localization,
            IPermissionService? permissions = null)
        {
            _auth = auth;
            _dialog = dialog;
            _loc = localization;
            _permissions = permissions;
            LoginCommand = new RelayCommand(ExecuteLogin);
        }

        private string _username = string.Empty;
        public string Username
        {
            get => _username;
            set => SetProperty(ref _username, value);
        }

        private string _password = string.Empty;
        public string Password
        {
            get => _password;
            set => SetProperty(ref _password, value);
        }

        private string _errorMessage = string.Empty;
        public string ErrorMessage
        {
            get => _errorMessage;
            set => SetProperty(ref _errorMessage, value);
        }

        public ICommand LoginCommand { get; }

        private void ExecuteLogin(object? parameter)
        {
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
            {
                ErrorMessage = _loc.Get("Login.ErrorEmpty");
                return;
            }

            try
            {
                var result = _auth.TryLogin(Username, Password);
                if (result.Success)
                {
                    var loginWindow = Application.Current.Windows.OfType<LoginWindow>().FirstOrDefault();

                    if (_auth.CurrentUser?.MustChangePassword == true)
                    {
                        var dialog = new ChangePasswordDialog(isForced: true, prefilledOldPassword: Password)
                        {
                            Owner = loginWindow
                        };

                        if (dialog.ShowDialog() != true)
                        {
                            _auth.Logout();
                            ErrorMessage = _loc.Get("Login.ErrorMustChange");
                            return;
                        }
                    }

                    try { _permissions?.Refresh(); } catch { /* best-effort */ }

                    var mainWindow = new MainWindow();
                    Application.Current.MainWindow = mainWindow;
                    mainWindow.Show();

                    loginWindow?.Close();
                }
                else
                {
                    ErrorMessage = result.Reason switch
                    {
                        LoginFailureReason.AccountLocked => _loc.Get("Login.ErrorLocked"),
                        LoginFailureReason.InvalidInput => _loc.Get("Login.ErrorEmpty"),
                        _ => _loc.Get("Login.Error")
                    };
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = _loc.Format("Login.ErrorException", ex.Message);
                AppLog.Error(ex, "Login error for user {Username}", Username);
            }
        }
    }

    /// <summary>
    /// Legacy RelayCommand που διατηρείται για συμβατότητα με τα υπάρχοντα XAML bindings.
    /// Νέοι ViewModels θα πρέπει να χρησιμοποιούν τα attributes <c>[RelayCommand]</c>
    /// του <c>CommunityToolkit.Mvvm</c>.
    /// </summary>
    public class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        private readonly Func<object?, bool>? _canExecute;

        public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object? parameter) => _canExecute == null || _canExecute(parameter);

        public void Execute(object? parameter) => _execute(parameter);
    }
}
