using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kronos.Models;

namespace Kronos.Services.Abstractions
{
    /// <summary>
    /// Dapper-powered, read-only repository για πελάτες. Προτιμάται έναντι του
    /// <see cref="IClientService"/> για grids/reports που δεν χρειάζονται writes,
    /// καθώς χρησιμοποιεί micro-ORM (χωρίς reflection overhead του manual reader)
    /// και υποστηρίζει async αιτήματα.
    /// </summary>
    public interface IClientReadRepository
    {
        Task<int> CountAsync(string? searchTerm = null, CancellationToken ct = default);

        Task<IReadOnlyList<Client>> GetPageAsync(
            int pageIndex, int pageSize, string? searchTerm = null, CancellationToken ct = default);

        Task<Client?> GetByIdAsync(int id, CancellationToken ct = default);

        Task<IReadOnlyList<Client>> SearchAsync(
            string? searchTerm, int limit = 500, CancellationToken ct = default);
    }

    public sealed class ObligationSummary
    {
        public int Id { get; init; }
        public int ClientId { get; init; }
        public string ClientName { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;
        public System.DateTime DueDate { get; init; }
        public string Status { get; init; } = string.Empty;
    }

    public interface IObligationsReadRepository
    {
        Task<IReadOnlyList<ObligationSummary>> GetUpcomingAsync(
            int daysAhead, CancellationToken ct = default);

        Task<IReadOnlyList<ObligationSummary>> GetOverdueAsync(CancellationToken ct = default);

        Task<int> CountByStatusAsync(string status, CancellationToken ct = default);
    }
}
