using System;
using System.Collections.Generic;
using System.Linq;
using Kronos.Models;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Παράγει dashboard summaries και notifications ως αναλύσεις πάνω από τα
    /// δεδομένα των άλλων services. Δεν διαβάζει απευθείας από τη βάση —
    /// έτσι είναι testable με mocked <see cref="IClientService"/>/<see cref="IObligationsService"/>.
    /// </summary>
    public sealed class NotificationService : INotificationService
    {
        private readonly IClientService _clients;
        private readonly IObligationsService _obligations;
        private readonly IDocumentsService _documents;

        public NotificationService(
            IClientService clients,
            IObligationsService obligations,
            IDocumentsService documents)
        {
            _clients = clients;
            _obligations = obligations;
            _documents = documents;
        }

        public DashboardSummary GetDashboardSummary(int upcomingDays = 30, int recentAuditLimit = 10)
        {
            var obligations = _obligations.GetAllObligations();
            var today = DateTime.Today;

            var pending = obligations.Where(o => !IsCompleted(o)).ToList();
            var completed = obligations.Where(IsCompleted).ToList();

            var overdue = pending
                .Where(o => o.DueDate.Date < today)
                .OrderBy(o => o.DueDate)
                .ToList();

            var upcomingLimit = today.AddDays(upcomingDays);
            var upcoming = pending
                .Where(o => o.DueDate.Date >= today && o.DueDate.Date <= upcomingLimit)
                .OrderBy(o => o.DueDate)
                .ToList();

            var dueToday = pending.Count(o => o.DueDate.Date == today);
            var weekEnd = today.AddDays(7);
            var dueThisWeek = pending.Count(o => o.DueDate.Date >= today && o.DueDate.Date <= weekEnd);

            return new DashboardSummary
            {
                TotalClients = _clients.GetAllClients().Count,
                TotalDocuments = _documents.GetAllDocuments().Count,
                PendingObligations = pending.Count,
                CompletedObligations = completed.Count,
                OverdueObligations = overdue.Count,
                DueTodayObligations = dueToday,
                DueThisWeekObligations = dueThisWeek,
                Overdue = overdue,
                Upcoming = upcoming,
                RecentActivity = SafeGetAuditRecent(recentAuditLimit),
            };
        }

        public List<Obligation> GetOverdueObligations()
        {
            var today = DateTime.Today;
            return _obligations.GetAllObligations()
                .Where(o => !IsCompleted(o) && o.DueDate.Date < today)
                .OrderBy(o => o.DueDate)
                .ToList();
        }

        public List<Obligation> GetUpcomingObligations(int days = 7)
        {
            var today = DateTime.Today;
            var limit = today.AddDays(days);
            return _obligations.GetAllObligations()
                .Where(o => !IsCompleted(o) && o.DueDate.Date >= today && o.DueDate.Date <= limit)
                .OrderBy(o => o.DueDate)
                .ToList();
        }

        private static bool IsCompleted(Obligation o) =>
            string.Equals(o.Status, "completed", StringComparison.OrdinalIgnoreCase);

        // Το audit feed δεν πρέπει να σπάσει το dashboard αν η βάση είναι offline.
        private static List<AuditService.AuditEntry> SafeGetAuditRecent(int limit)
        {
            try
            {
                return AuditService.GetRecent(limit);
            }
            catch (Exception ex)
            {
                AppLog.Warn("Failed to load recent audit entries: {Error}", ex.Message);
                return new List<AuditService.AuditEntry>();
            }
        }
    }
}
