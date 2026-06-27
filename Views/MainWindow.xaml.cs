using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Kronos;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.Services.Interop;
using Kronos.Views.Pages;

namespace Kronos.Views
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private readonly INotificationService _notifications;
        private readonly IPermissionService? _permissions;
        private DispatcherTimer? _sessionIdleTimer;

        public event PropertyChangedEventHandler? PropertyChanged;

        public object? CurrentUser => AuthService.CurrentUser;

        // Permission-driven menu visibility. Το RBAC κάνει "hide" (όχι μόνο disable)
        // για να μη δει καν τις καταχωρήσεις ο μη-εξουσιοδοτημένος χρήστης.
        public bool CanViewClients     => _permissions?.Can(Permission.ClientsView)      ?? true;
        public bool CanViewObligations => _permissions?.Can(Permission.ObligationsView)  ?? true;
        public bool CanViewDocuments   => _permissions?.Can(Permission.DocumentsView)    ?? true;
        public bool CanViewReports     => _permissions?.Can(Permission.ReportsView)      ?? true;
        public bool CanAccessDatabase  => _permissions?.Can(Permission.DatabaseExplorer) ?? true;

        private int _overdueCount;
        public int OverdueCount
        {
            get => _overdueCount;
            private set
            {
                if (_overdueCount == value) return;
                _overdueCount = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OverdueCount)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasOverdue)));
            }
        }

        public bool HasOverdue => OverdueCount > 0;

        public MainWindow()
        {
            try
            {
                InitializeComponent();
                _notifications = App.GetService<INotificationService>();
                try { _permissions = App.GetService<IPermissionService>(); }
                catch { _permissions = null; }

                // Όταν αλλάξει ο τρέχων ρόλος (π.χ. μετά από login), ενημερώνουμε
                // τις CanView* ώστε το sidebar να ξανα-αποκαλύψει κρυμμένα menus.
                if (_permissions is not null)
                {
                    _permissions.PropertyChanged += (_, __) => RaiseAllPermissionProperties();
                }

                DataContext = this;

                ContentFrame.Navigate(new DashboardPage());
                if (DashboardButton != null) SetActiveButton(DashboardButton);

                RefreshOverdueBadge();
                ShowStartupOverdueToastIfNeeded();

                try { StartSessionIdleTimer(); } catch (Exception ex) { AppLog.Warn("Session idle timer: {Err}", ex.Message); }
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error initializing MainWindow");
                MessageBox.Show($"Σφάλμα κατά την εκκίνηση της εφαρμογής:\n{ex.Message}",
                    "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                throw;
            }
        }

        private void RaiseAllPermissionProperties()
        {
            foreach (var prop in new[] {
                nameof(CanViewClients), nameof(CanViewObligations),
                nameof(CanViewDocuments), nameof(CanViewReports),
                nameof(CanAccessDatabase) })
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
            }
        }

        private void RefreshOverdueBadge()
        {
            try
            {
                OverdueCount = _notifications.GetOverdueObligations().Count;
            }
            catch (Exception ex)
            {
                AppLog.Warn("Could not refresh overdue badge: {Error}", ex.Message);
                OverdueCount = 0;
            }
        }

        private void ShowStartupOverdueToastIfNeeded()
        {
            try
            {
                var overdue = _notifications.GetOverdueObligations();
                if (overdue.Count == 0) return;

                var preview = string.Join(Environment.NewLine,
                    overdue.GetRange(0, Math.Min(5, overdue.Count))
                           .ConvertAll(o => $"• {o.DueDate:dd/MM/yyyy} — {o.Title}"));

                var more = overdue.Count > 5 ? $"{Environment.NewLine}…και άλλες {overdue.Count - 5}." : string.Empty;

                MessageBox.Show(
                    $"Υπάρχουν {overdue.Count} ληξιπρόθεσμες υποχρεώσεις:{Environment.NewLine}{Environment.NewLine}{preview}{more}",
                    "Ειδοποίηση",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppLog.Warn("Could not show startup toast: {Error}", ex.Message);
            }
        }

        private void NavigationButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is not Button button) return;

                SetActiveButton(button);

                switch (button.Name)
                {
                    case "DashboardButton":
                        ContentFrame.Navigate(new DashboardPage());
                        RefreshOverdueBadge();
                        break;
                    case "ClientsButton":
                        ContentFrame.Navigate(new ClientsPage());
                        break;
                    case "ObligationsButton":
                        ContentFrame.Navigate(new ObligationsPage());
                        RefreshOverdueBadge();
                        break;
                    case "DocumentsButton":
                        ContentFrame.Navigate(new DocumentsPage());
                        break;
                    case "ReportsButton":
                        ContentFrame.Navigate(new ReportsPage());
                        break;
                    case "DatabaseButton":
                        ContentFrame.Navigate(new DatabaseExplorerPage());
                        break;
                    case "SettingsButton":
                        ContentFrame.Navigate(new SettingsPage());
                        break;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error navigating to page");
                MessageBox.Show($"Σφάλμα κατά τη φόρτωση της σελίδας:\n{ex.Message}",
                    "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SetActiveButton(Button activeButton)
        {
            try
            {
                if (activeButton == null) return;

                var defaultStyle = FindResource("SidebarButtonStyle") as Style;
                var activeStyle = FindResource("SidebarButtonActiveStyle") as Style;

                if (defaultStyle != null)
                {
                    if (DashboardButton != null) DashboardButton.Style = defaultStyle;
                    if (ClientsButton != null) ClientsButton.Style = defaultStyle;
                    if (ObligationsButton != null) ObligationsButton.Style = defaultStyle;
                    if (DocumentsButton != null) DocumentsButton.Style = defaultStyle;
                    if (ReportsButton != null) ReportsButton.Style = defaultStyle;
                    if (DatabaseButton != null) DatabaseButton.Style = defaultStyle;
                    if (SettingsButton != null) SettingsButton.Style = defaultStyle;
                }

                if (activeStyle != null)
                {
                    activeButton.Style = activeStyle;
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn("Error setting active button style: {Error}", ex.Message);
            }
        }

        private void LogoutButton_Click(object sender, RoutedEventArgs e)
        {
            AuthService.Logout();
            var loginWindow = new LoginWindow();
            loginWindow.Show();
            Close();
        }

        /// <summary>Κλειδίωμα μετά από global αδράνεια (User32), μόνο αν <see cref="SecuritySettings.SessionIdleLockMinutes"/> &gt; 0.</summary>
        private void StartSessionIdleTimer()
        {
            _sessionIdleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            _sessionIdleTimer.Tick += (_, _) =>
            {
                try
                {
                    int min;
                    try { min = App.GetService<AppSettings>().Security.SessionIdleLockMinutes; }
                    catch { return; }
                    if (min <= 0) return;
                    if (UserIdleTime.IdleSeconds < min * 60) return;

                    _sessionIdleTimer?.Stop();
                    var dlg = new SessionLockWindow
                    {
                        Owner = this,
                    };
                    dlg.ShowDialog();
                }
                catch (Exception ex)
                {
                    AppLog.Debug("Session lock dialog: {Error}", ex.Message);
                }
                finally
                {
                    _sessionIdleTimer?.Start();
                }
            };
            _sessionIdleTimer.Start();
        }
    }
}
