using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using Kronos.Models;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Dapper-based read repository for clients.
    ///
    /// Σημείωση: Το System.Data.SQLite.Core δεν υποστηρίζει πλήρως async
    /// (οι Async μέθοδοι του Dapper τρέχουν συγχρονικά κάτω από το καπό για SQLite).
    /// Επιστρέφουμε παρόλα αυτά <see cref="Task"/> ώστε οι callers σε UI thread
    /// να μπορούν να χρησιμοποιούν await + <c>ConfigureAwait(false)</c>.
    /// </summary>
    public sealed class ClientReadRepository : IClientReadRepository
    {
        public Task<int> CountAsync(string? searchTerm = null, CancellationToken ct = default)
        {
            using var conn = new SQLiteConnection(DatabaseService.ConnectionString);
            conn.Open();

            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                return Task.FromResult(conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Clients"));
            }

            var pattern = SqlLikeEscaper.ToContainsPattern(searchTerm);
            const string sql = @"
                SELECT COUNT(*) FROM Clients
                WHERE Name LIKE @q ESCAPE '\' COLLATE NOCASE
                   OR AFM LIKE @q ESCAPE '\'
                   OR Email LIKE @q ESCAPE '\' COLLATE NOCASE
                   OR Phone LIKE @q ESCAPE '\'
                   OR Cellphone LIKE @q ESCAPE '\'";
            return Task.FromResult(conn.ExecuteScalar<int>(sql, new { q = pattern }));
        }

        public Task<IReadOnlyList<Client>> GetPageAsync(
            int pageIndex, int pageSize, string? searchTerm = null, CancellationToken ct = default)
        {
            if (pageIndex < 0) pageIndex = 0;
            if (pageSize <= 0) pageSize = 50;

            using var conn = new SQLiteConnection(DatabaseService.ConnectionString);
            conn.Open();

            string sql;
            object args;
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                sql = @"SELECT * FROM Clients ORDER BY Name COLLATE NOCASE
                        LIMIT @limit OFFSET @offset";
                args = new { limit = pageSize, offset = pageIndex * pageSize };
            }
            else
            {
                var pattern = SqlLikeEscaper.ToContainsPattern(searchTerm);
                sql = @"SELECT * FROM Clients
                        WHERE Name LIKE @q ESCAPE '\' COLLATE NOCASE
                           OR AFM LIKE @q ESCAPE '\'
                           OR Email LIKE @q ESCAPE '\' COLLATE NOCASE
                           OR Phone LIKE @q ESCAPE '\'
                           OR Cellphone LIKE @q ESCAPE '\'
                        ORDER BY Name COLLATE NOCASE
                        LIMIT @limit OFFSET @offset";
                args = new { q = pattern, limit = pageSize, offset = pageIndex * pageSize };
            }

            var list = conn.Query<Client>(sql, args).ToList();
            return Task.FromResult<IReadOnlyList<Client>>(list);
        }

        public Task<Client?> GetByIdAsync(int id, CancellationToken ct = default)
        {
            using var conn = new SQLiteConnection(DatabaseService.ConnectionString);
            conn.Open();
            var c = conn.QuerySingleOrDefault<Client>(
                "SELECT * FROM Clients WHERE Id = @id", new { id });
            return Task.FromResult<Client?>(c);
        }

        public Task<IReadOnlyList<Client>> SearchAsync(
            string? searchTerm, int limit = 500, CancellationToken ct = default)
        {
            using var conn = new SQLiteConnection(DatabaseService.ConnectionString);
            conn.Open();

            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                var all = conn.Query<Client>(
                    "SELECT * FROM Clients ORDER BY Name COLLATE NOCASE LIMIT @limit",
                    new { limit = Math.Max(1, limit) }).ToList();
                return Task.FromResult<IReadOnlyList<Client>>(all);
            }

            var pattern = SqlLikeEscaper.ToContainsPattern(searchTerm);
            const string sql = @"
                SELECT * FROM Clients
                WHERE Name LIKE @q ESCAPE '\' COLLATE NOCASE
                   OR AFM LIKE @q ESCAPE '\'
                   OR Email LIKE @q ESCAPE '\' COLLATE NOCASE
                   OR Phone LIKE @q ESCAPE '\'
                   OR Cellphone LIKE @q ESCAPE '\'
                ORDER BY Name COLLATE NOCASE
                LIMIT @limit";

            var list = conn.Query<Client>(sql, new { q = pattern, limit = Math.Max(1, limit) }).ToList();
            return Task.FromResult<IReadOnlyList<Client>>(list);
        }
    }

    public sealed class ObligationsReadRepository : IObligationsReadRepository
    {
        public Task<IReadOnlyList<ObligationSummary>> GetUpcomingAsync(
            int daysAhead, CancellationToken ct = default)
        {
            if (daysAhead < 0) daysAhead = 0;
            using var conn = new SQLiteConnection(DatabaseService.ConnectionString);
            conn.Open();

            const string sql = @"
                SELECT o.Id, o.ClientId, c.Name AS ClientName,
                       o.Title, o.Category, o.DueDate, o.Status
                FROM Obligations o
                LEFT JOIN Clients c ON c.Id = o.ClientId
                WHERE date(o.DueDate) >= date('now')
                  AND date(o.DueDate) <= date('now', @win)
                  AND LOWER(COALESCE(o.Status,'')) <> 'completed'
                ORDER BY o.DueDate ASC";

            var list = conn.Query<ObligationSummary>(sql,
                new { win = $"+{daysAhead} days" }).ToList();
            return Task.FromResult<IReadOnlyList<ObligationSummary>>(list);
        }

        public Task<IReadOnlyList<ObligationSummary>> GetOverdueAsync(CancellationToken ct = default)
        {
            using var conn = new SQLiteConnection(DatabaseService.ConnectionString);
            conn.Open();
            const string sql = @"
                SELECT o.Id, o.ClientId, c.Name AS ClientName,
                       o.Title, o.Category, o.DueDate, o.Status
                FROM Obligations o
                LEFT JOIN Clients c ON c.Id = o.ClientId
                WHERE date(o.DueDate) < date('now')
                  AND LOWER(COALESCE(o.Status,'')) <> 'completed'
                ORDER BY o.DueDate ASC";

            var list = conn.Query<ObligationSummary>(sql).ToList();
            return Task.FromResult<IReadOnlyList<ObligationSummary>>(list);
        }

        public Task<int> CountByStatusAsync(string status, CancellationToken ct = default)
        {
            using var conn = new SQLiteConnection(DatabaseService.ConnectionString);
            conn.Open();
            var count = conn.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM Obligations WHERE LOWER(COALESCE(Status,'')) = LOWER(@s)",
                new { s = status ?? string.Empty });
            return Task.FromResult(count);
        }
    }
}
