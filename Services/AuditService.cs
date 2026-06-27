using System;
using System.Collections.Generic;
using System.Data.SQLite;

namespace Kronos.Services
{
    /// <summary>
    /// Καταγράφει ενέργειες χρηστών (δημιουργία/τροποποίηση/διαγραφή
    /// πελατών, υποχρεώσεων, εγγράφων, logins, αλλαγές κωδικών) σε πίνακα
    /// AuditLogs για σκοπούς συμμόρφωσης και traceability.
    /// </summary>
    public static class AuditService
    {
        public const string ActionCreate = "CREATE";
        public const string ActionUpdate = "UPDATE";
        public const string ActionDelete = "DELETE";
        public const string ActionLogin = "LOGIN";
        public const string ActionLogout = "LOGOUT";
        public const string ActionLoginFailed = "LOGIN_FAILED";
        public const string ActionPasswordChange = "PASSWORD_CHANGE";
        public const string ActionAppSettings = "APP_SETTINGS";

        public class AuditEntry
        {
            public int Id { get; set; }
            public DateTime Timestamp { get; set; }
            public string Username { get; set; } = string.Empty;
            public string Action { get; set; } = string.Empty;
            public string EntityType { get; set; } = string.Empty;
            public int? EntityId { get; set; }
            public string? Details { get; set; }
        }

        /// <summary>
        /// Δημιουργεί τον πίνακα AuditLogs αν δεν υπάρχει. Καλείται από
        /// το DatabaseService κατά την αρχικοποίηση.
        /// </summary>
        public static void EnsureSchema(SQLiteConnection connection)
        {
            const string ddl = @"
                CREATE TABLE IF NOT EXISTS AuditLogs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Timestamp DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    Username TEXT NOT NULL,
                    Action TEXT NOT NULL,
                    EntityType TEXT NOT NULL,
                    EntityId INTEGER,
                    Details TEXT
                );
                CREATE INDEX IF NOT EXISTS IX_AuditLogs_Timestamp ON AuditLogs(Timestamp);
                CREATE INDEX IF NOT EXISTS IX_AuditLogs_Entity ON AuditLogs(EntityType, EntityId);
            ";

            using var command = new SQLiteCommand(ddl, connection);
            command.ExecuteNonQuery();
        }

        public static void Log(string action, string entityType, int? entityId = null, string? details = null)
        {
            try
            {
                var username = AuthService.CurrentUser?.Username ?? "system";

                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();

                const string insert = @"
                    INSERT INTO AuditLogs (Username, Action, EntityType, EntityId, Details)
                    VALUES (@username, @action, @entityType, @entityId, @details)";

                using var command = new SQLiteCommand(insert, connection);
                command.Parameters.AddWithValue("@username", username);
                command.Parameters.AddWithValue("@action", action);
                command.Parameters.AddWithValue("@entityType", entityType);
                command.Parameters.AddWithValue("@entityId", (object?)entityId ?? DBNull.Value);
                command.Parameters.AddWithValue("@details", (object?)details ?? DBNull.Value);
                command.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                // Το audit logging δεν πρέπει ποτέ να ρίξει την κύρια λειτουργία.
                AppLog.Warn("Audit logging failed for action {Action} on {EntityType}#{EntityId}: {Error}",
                    action, entityType, entityId, ex.Message);
            }
        }

        public static List<AuditEntry> GetRecent(int limit = 500)
        {
            var list = new List<AuditEntry>();

            try
            {
                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();

                const string query = @"
                    SELECT Id, Timestamp, Username, Action, EntityType, EntityId, Details
                    FROM AuditLogs
                    ORDER BY Id DESC
                    LIMIT @limit";

                using var command = new SQLiteCommand(query, connection);
                command.Parameters.AddWithValue("@limit", limit);

                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(new AuditEntry
                    {
                        Id = reader.GetInt32(0),
                        Timestamp = reader.GetDateTime(1),
                        Username = reader.GetString(2),
                        Action = reader.GetString(3),
                        EntityType = reader.GetString(4),
                        EntityId = reader.IsDBNull(5) ? (int?)null : reader.GetInt32(5),
                        Details = reader.IsDBNull(6) ? null : reader.GetString(6)
                    });
                }
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Failed to retrieve audit log entries");
            }

            return list;
        }
    }
}
