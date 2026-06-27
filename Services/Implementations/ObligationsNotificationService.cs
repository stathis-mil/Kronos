using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Kronos.Models;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Background hosted service που ελέγχει περιοδικά τις επερχόμενες /
    /// εκπρόθεσμες υποχρεώσεις και — αν είναι ρυθμισμένο — αποστέλλει
    /// email σύνοψη στον default recipient.
    ///
    /// Η συχνότητα ορίζεται από το <see cref="NotificationSettings.CheckIntervalHours"/>
    /// (default: 12h). Πρώτος έλεγχος γίνεται 1 λεπτό μετά την εκκίνηση.
    /// </summary>
    public sealed class ObligationsNotificationService : BackgroundService
    {
        private readonly IObligationsService _obligations;
        private readonly IClientService _clients;
        private readonly IEmailSender _email;
        private readonly IOptionsMonitor<NotificationSettings> _monitor;

        public ObligationsNotificationService(
            IObligationsService obligations,
            IClientService clients,
            IEmailSender email,
            IOptionsMonitor<NotificationSettings> monitor)
        {
            _obligations = obligations;
            _clients = clients;
            _email = email;
            _monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));

            _monitor.OnChange(ns => AppLog.Info(
                "NotificationSettings reloaded: EmailEnabled={On}, Interval={H}h, DaysBefore={D}, Recipient={R}",
                ns.EmailEnabled, ns.CheckIntervalHours, ns.DaysBeforeDue,
                string.IsNullOrWhiteSpace(ns.DefaultRecipient) ? "(none)" : ns.DefaultRecipient));
        }

        private NotificationSettings _settings => _monitor.CurrentValue;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            AppLog.Info("ObligationsNotificationService started. Interval: {Hours}h, DaysBeforeDue: {Days}",
                _settings.CheckIntervalHours, _settings.DaysBeforeDue);

            // Αρχική καθυστέρηση ώστε να μην καθυστερεί το startup.
            try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await CheckAndNotifyAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    AppLog.Error(ex, "ObligationsNotificationService: unexpected error");
                }

                try
                {
                    await Task.Delay(
                        TimeSpan.FromHours(Math.Max(1, _settings.CheckIntervalHours)),
                        stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { return; }
            }
        }

        /// <summary>Public για unit testing ή manual trigger από UI.</summary>
        public async Task<int> CheckAndNotifyAsync(CancellationToken ct = default)
        {
            var today = DateTime.Today;
            var threshold = today.AddDays(Math.Max(0, _settings.DaysBeforeDue));

            var all = _obligations.GetAllObligations();
            var upcoming = all
                .Where(o => !IsCompleted(o) && o.DueDate.Date >= today && o.DueDate.Date <= threshold)
                .ToList();
            var overdue = all
                .Where(o => !IsCompleted(o) && o.DueDate.Date < today)
                .ToList();

            if (!upcoming.Any() && !overdue.Any())
            {
                AppLog.Debug("Notification check: no upcoming/overdue obligations");
                return 0;
            }

            AppLog.Info("Notification check: {Upcoming} upcoming, {Overdue} overdue",
                upcoming.Count, overdue.Count);

            if (_settings.EmailEnabled && _email.IsConfigured && !string.IsNullOrWhiteSpace(_settings.DefaultRecipient))
            {
                var msg = BuildEmailSummary(upcoming, overdue);
                await _email.SendAsync(msg, ct).ConfigureAwait(false);
            }

            return upcoming.Count + overdue.Count;
        }

        private EmailMessage BuildEmailSummary(List<Obligation> upcoming, List<Obligation> overdue)
        {
            var clientsById = _clients.GetAllClients().ToDictionary(c => c.Id, c => c.Name);

            var html = new StringBuilder();
            html.Append("<html><body style='font-family:Segoe UI,Arial,sans-serif'>");
            html.Append($"<h2 style='color:#b91c1c'>Ειδοποιήσεις Υποχρεώσεων</h2>");
            html.Append($"<p>Ημερομηνία ελέγχου: <b>{DateTime.Now:dd/MM/yyyy HH:mm}</b></p>");

            if (overdue.Any())
            {
                html.Append("<h3 style='color:#dc2626'>Εκπρόθεσμες</h3><ul>");
                foreach (var o in overdue.OrderBy(o => o.DueDate))
                {
                    clientsById.TryGetValue(o.ClientId, out var name);
                    html.Append($"<li><b>{System.Net.WebUtility.HtmlEncode(o.Title)}</b> — {System.Net.WebUtility.HtmlEncode(name ?? "(άγνωστος)")} — λήξη {o.DueDate:dd/MM/yyyy}</li>");
                }
                html.Append("</ul>");
            }

            if (upcoming.Any())
            {
                html.Append($"<h3 style='color:#92400e'>Εντός {_settings.DaysBeforeDue} ημερών</h3><ul>");
                foreach (var o in upcoming.OrderBy(o => o.DueDate))
                {
                    clientsById.TryGetValue(o.ClientId, out var name);
                    html.Append($"<li><b>{System.Net.WebUtility.HtmlEncode(o.Title)}</b> — {System.Net.WebUtility.HtmlEncode(name ?? "(άγνωστος)")} — λήξη {o.DueDate:dd/MM/yyyy}</li>");
                }
                html.Append("</ul>");
            }

            html.Append("<hr/><small>Kronos — αυτοματοποιημένη ειδοποίηση.</small></body></html>");

            return new EmailMessage
            {
                To = new[] { _settings.DefaultRecipient! },
                Subject = $"[Kronos] {overdue.Count} εκπρόθεσμες / {upcoming.Count} επερχόμενες",
                BodyHtml = html.ToString(),
            };
        }

        private static bool IsCompleted(Obligation o) =>
            string.Equals(o.Status, "completed", StringComparison.OrdinalIgnoreCase);
    }
}
