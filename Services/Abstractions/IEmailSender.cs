using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Kronos.Services.Abstractions
{
    public sealed class EmailMessage
    {
        public IReadOnlyList<string> To { get; init; } = System.Array.Empty<string>();
        public string Subject { get; init; } = string.Empty;
        public string BodyHtml { get; init; } = string.Empty;
        public string? BodyText { get; init; }
        public IReadOnlyList<string> Attachments { get; init; } = System.Array.Empty<string>();
    }

    public interface IEmailSender
    {
        /// <summary>True αν οι SMTP ρυθμίσεις είναι έγκυρες ώστε να γίνει αποστολή.</summary>
        bool IsConfigured { get; }

        Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default);
    }

    public interface ISmsSender
    {
        bool IsConfigured { get; }
        Task<bool> SendAsync(string toNumber, string body, CancellationToken ct = default);
    }
}
