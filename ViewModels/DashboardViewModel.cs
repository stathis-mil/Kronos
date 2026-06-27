using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Kronos.Models;
using Kronos.Services;
using Kronos.Services.Abstractions;
using AuditEntry = Kronos.Services.AuditService.AuditEntry;

namespace Kronos.ViewModels
{
    public class DashboardViewModel : BaseViewModel
    {
        private readonly INotificationService _notifications;
        private readonly IDialogService _dialog;

        public DashboardViewModel(INotificationService notifications, IDialogService dialog)
        {
            _notifications = notifications;
            _dialog = dialog;

            RefreshCommand = new RelayCommand(_ => Refresh());
            Refresh();
        }

        public ObservableCollection<Obligation> Overdue { get; } = new();
        public ObservableCollection<Obligation> Upcoming { get; } = new();
        public ObservableCollection<AuditEntry> RecentActivity { get; } = new();

        private int _totalClients;
        public int TotalClients
        {
            get => _totalClients;
            set => SetProperty(ref _totalClients, value);
        }

        private int _totalDocuments;
        public int TotalDocuments
        {
            get => _totalDocuments;
            set => SetProperty(ref _totalDocuments, value);
        }

        private int _pendingObligations;
        public int PendingObligations
        {
            get => _pendingObligations;
            set => SetProperty(ref _pendingObligations, value);
        }

        private int _completedObligations;
        public int CompletedObligations
        {
            get => _completedObligations;
            set => SetProperty(ref _completedObligations, value);
        }

        private int _overdueObligations;
        public int OverdueObligations
        {
            get => _overdueObligations;
            set
            {
                if (SetProperty(ref _overdueObligations, value))
                {
                    OnPropertyChanged(nameof(HasOverdue));
                }
            }
        }

        public bool HasOverdue => OverdueObligations > 0;

        private int _dueTodayObligations;
        public int DueTodayObligations
        {
            get => _dueTodayObligations;
            set => SetProperty(ref _dueTodayObligations, value);
        }

        private int _dueThisWeekObligations;
        public int DueThisWeekObligations
        {
            get => _dueThisWeekObligations;
            set => SetProperty(ref _dueThisWeekObligations, value);
        }

        private string _lastUpdated = string.Empty;
        public string LastUpdated
        {
            get => _lastUpdated;
            set => SetProperty(ref _lastUpdated, value);
        }

        public ICommand RefreshCommand { get; }

        private void Refresh()
        {
            try
            {
                var summary = _notifications.GetDashboardSummary(upcomingDays: 30, recentAuditLimit: 10);

                TotalClients = summary.TotalClients;
                TotalDocuments = summary.TotalDocuments;
                PendingObligations = summary.PendingObligations;
                CompletedObligations = summary.CompletedObligations;
                OverdueObligations = summary.OverdueObligations;
                DueTodayObligations = summary.DueTodayObligations;
                DueThisWeekObligations = summary.DueThisWeekObligations;

                Overdue.Clear();
                foreach (var o in summary.Overdue) Overdue.Add(o);

                Upcoming.Clear();
                foreach (var o in summary.Upcoming) Upcoming.Add(o);

                RecentActivity.Clear();
                foreach (var a in summary.RecentActivity) RecentActivity.Add(a);

                LastUpdated = $"Τελευταία ενημέρωση: {DateTime.Now:dd/MM/yyyy HH:mm:ss}";
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Failed to refresh dashboard");
                _dialog.ShowError($"Σφάλμα κατά την ενημέρωση του dashboard:\n{ex.Message}");
            }
        }
    }
}
