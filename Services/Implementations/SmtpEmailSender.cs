using System;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Παραγωγή email αποστολής μέσω SMTP. Διαβάζει ρυθμίσεις από το
    /// <see cref="EmailSettings"/>. Αν δεν έχει host/from, το <see cref="IsConfigured"/>
    /// επιστρέφει false και το send καταγράφεται ως warning.
    ///
    /// Υποστηρίζει <see cref="IOptionsMonitor{TOptions}"/> ώστε αλλαγές στο
    /// appsettings.json να ανακλώνται χωρίς restart — ιδιαίτερα χρήσιμο για
    /// SMTP credentials rotation και hosting setup.
    /// </summary>
    public sealed class SmtpEmailSender : IEmailSender
    {
        private readonly IOptionsMonitor<EmailSettings> _monitor;

        public SmtpEmailSender(IOptionsMonitor<EmailSettings> monitor)
        {
            _monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
        }

        private EmailSettings Current => _monitor.CurrentValue;

        public bool IsConfigured
        {
            get
            {
                var s = Current;
                return !string.IsNullOrWhiteSpace(s.SmtpHost) &&
                       !string.IsNullOrWhiteSpace(s.FromAddress);
            }
        }

        public async Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (!IsConfigured)
            {
                AppLog.Warn("Email send skipped — SMTP not configured");
                return false;
            }

            if (message.To == null || message.To.Count == 0)
            {
                AppLog.Warn("Email send skipped — no recipients");
                return false;
            }

            try
            {
                var s = Current;
                using var client = new SmtpClient(s.SmtpHost!, s.SmtpPort)
                {
                    EnableSsl = s.UseSsl,
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    UseDefaultCredentials = false,
                };

                if (!string.IsNullOrEmpty(s.Username))
                {
                    client.Credentials = new NetworkCredential(s.Username, s.Password ?? string.Empty);
                }

                using var mail = new MailMessage
                {
                    From = new MailAddress(s.FromAddress, s.FromDisplayName),
                    Subject = message.Subject,
                    Body = string.IsNullOrEmpty(message.BodyHtml) ? (message.BodyText ?? string.Empty) : message.BodyHtml,
                    IsBodyHtml = !string.IsNullOrEmpty(message.BodyHtml),
                };
                foreach (var addr in message.To) mail.To.Add(addr);

                foreach (var attachment in message.Attachments)
                {
                    if (File.Exists(attachment))
                        mail.Attachments.Add(new Attachment(attachment));
                }

                await client.SendMailAsync(mail, ct).ConfigureAwait(false);
                AppLog.Info("Email sent: {Subject} → {To}", message.Subject, string.Join(",", message.To));
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Failed to send email: {Subject}", message.Subject);
                return false;
            }
        }
    }
}
