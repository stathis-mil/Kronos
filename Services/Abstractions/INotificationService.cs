using System.Collections.Generic;
using Kronos.Models;
using AuditEntry = Kronos.Services.AuditService.AuditEntry;

namespace Kronos.Services.Abstractions
{
    /// <summary>
    /// Αναλύει τις υποχρεώσεις σε time-buckets (ληξιπρόθεσμες, σήμερα, αυτή την εβδομάδα κλπ.)
    /// για χρήση στο Dashboard και τα notifications. Όλες οι μέθοδοι είναι καθαρές (no side-effects)
    /// ώστε να είναι εύκολα testable.
    /// </summary>
    public interface INotificationService
    {
        /// <summary>Φορτώνει KPIs + bucketed pending obligations + πρόσφατο audit feed.</summary>
        DashboardSummary GetDashboardSummary(int upcomingDays = 30, int recentAuditLimit = 10);

        /// <summary>
        /// Επιστρέφει μόνο τις ληξιπρόθεσμες υποχρεώσεις (Status != completed, DueDate &lt; σήμερα).
        /// Χρησιμοποιείται για badge count στο sidebar + startup toast.
        /// </summary>
        List<Obligation> GetOverdueObligations();

        /// <summary>Υποχρεώσεις που λήγουν σε [σήμερα, σήμερα+days].</summary>
        List<Obligation> GetUpcomingObligations(int days = 7);
    }

    public sealed class DashboardSummary
    {
        public int TotalClients { get; set; }
        public int TotalDocuments { get; set; }
        public int PendingObligations { get; set; }
        public int CompletedObligations { get; set; }
        public int OverdueObligations { get; set; }
        public int DueTodayObligations { get; set; }
        public int DueThisWeekObligations { get; set; }

        public List<Obligation> Overdue { get; set; } = new();
        public List<Obligation> Upcoming { get; set; } = new();
        public List<AuditEntry> RecentActivity { get; set; } = new();
    }
}
