using System;
using System.Data.SQLite;
using System.IO;
using Kronos.Models;

namespace Kronos.Services
{
    public class DatabaseService
    {
        public static string DbPath => AppPaths.DbPath;
        public static string ConnectionString => AppPaths.ConnectionString;

        public static void InitializeDatabase()
        {
            // Δημιουργία όλων των απαραίτητων φακέλων στο %LOCALAPPDATA%
            // και one-time migration από legacy BaseDirectory αν χρειάζεται.
            AppPaths.EnsureDirectories();

            if (!File.Exists(AppPaths.DbPath))
            {
                SQLiteConnection.CreateFile(AppPaths.DbPath);
            }

            using var connection = new SQLiteConnection(AppPaths.ConnectionString);
            connection.Open();

            // Create Users table
            var createUsersTable = @"
                CREATE TABLE IF NOT EXISTS Users (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Username TEXT UNIQUE NOT NULL,
                    PasswordHash TEXT NOT NULL,
                    Role TEXT NOT NULL DEFAULT 'accountant',
                    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    MustChangePassword INTEGER NOT NULL DEFAULT 0,
                    PasswordChangedAt DATETIME
                )";

            // Create Clients table
            var createClientsTable = @"
                CREATE TABLE IF NOT EXISTS Clients (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL,
                    AFM TEXT UNIQUE NOT NULL,
                    Email TEXT,
                    Phone TEXT,
                    Phone2 TEXT,
                    Cellphone TEXT,
                    JobAddress TEXT,
                    JobCity TEXT,
                    JobPostcode TEXT,
                    HomeAddress TEXT,
                    HomeCity TEXT,
                    HomePostcode TEXT,
                    Address TEXT,
                    DOY TEXT,
                    Job TEXT,
                    AMKA TEXT,
                    IBAN TEXT,
                    Bank TEXT,
                    Notes TEXT,
                    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                )";

            // Create Obligations table
            var createObligationsTable = @"
                CREATE TABLE IF NOT EXISTS Obligations (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ClientId INTEGER NOT NULL,
                    Title TEXT NOT NULL,
                    Category TEXT NOT NULL DEFAULT 'Άλλο',
                    DueDate DATETIME NOT NULL,
                    Status TEXT NOT NULL DEFAULT 'pending',
                    Notes TEXT,
                    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    FOREIGN KEY (ClientId) REFERENCES Clients(Id) ON DELETE CASCADE
                )";

            // Create Documents table
            var createDocumentsTable = @"
                CREATE TABLE IF NOT EXISTS Documents (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ClientId INTEGER NOT NULL,
                    FileName TEXT NOT NULL,
                    FilePath TEXT NOT NULL,
                    UploadDate DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    Description TEXT,
                    FOREIGN KEY (ClientId) REFERENCES Clients(Id) ON DELETE CASCADE
                )";

            using (var command = new SQLiteCommand(createUsersTable, connection))
            {
                command.ExecuteNonQuery();
            }

            using (var command = new SQLiteCommand(createClientsTable, connection))
            {
                command.ExecuteNonQuery();
            }

            using (var command = new SQLiteCommand(createObligationsTable, connection))
            {
                command.ExecuteNonQuery();
            }

            using (var command = new SQLiteCommand(createDocumentsTable, connection))
            {
                command.ExecuteNonQuery();
            }

            // Migrate existing Clients table to add new columns
            MigrateClientsTable(connection);

            // Migrate Users table με νέες στήλες MustChangePassword / PasswordChangedAt
            MigrateUsersTable(connection);

            // Δημιουργία πίνακα AuditLogs
            AuditService.EnsureSchema(connection);

            // Indexes για frequently-queried columns (SQL-level search performance)
            EnsureIndexes(connection);

            // Create default admin user if no users exist (με MustChangePassword = 1)
            var checkUsersQuery = "SELECT COUNT(*) FROM Users";
            using (var command = new SQLiteCommand(checkUsersQuery, connection))
            {
                var count = Convert.ToInt32(command.ExecuteScalar());
                if (count == 0)
                {
                    var passwordHash = BCrypt.Net.BCrypt.HashPassword("admin123");
                    // E2E / αυτοματοποιημένα smoke tests: KRONOS_E2E=1 → skip υποχρεωτική αλλαγή κωδικού.
                    var e2E = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("KRONOS_E2E"));
                    var mustChange = e2E ? 0 : 1;
                    var insertAdmin = @"INSERT INTO Users 
                        (Username, PasswordHash, Role, MustChangePassword) 
                        VALUES (@username, @passwordHash, @role, @mustChange)";
                    using (var insertCommand = new SQLiteCommand(insertAdmin, connection))
                    {
                        insertCommand.Parameters.AddWithValue("@username", "admin");
                        insertCommand.Parameters.AddWithValue("@passwordHash", passwordHash);
                        insertCommand.Parameters.AddWithValue("@role", "admin");
                        insertCommand.Parameters.AddWithValue("@mustChange", mustChange);
                        insertCommand.ExecuteNonQuery();
                    }
                }
                else
                {
                    // Για υπάρχουσες εγκαταστάσεις: αν κάποιος λογαριασμός ακόμα χρησιμοποιεί
                    // τον default κωδικό 'admin123', σήμανε τον ως MustChangePassword.
                    FlagDefaultPasswordUsers(connection);
                }
            }

            // One-time migration: κρυπτογράφηση plaintext credentials πελατών
            MigrateClientCredentialsToEncrypted(connection);

            connection.Close();
        }

        /// <summary>
        /// Δημιουργία indexes σε πεδία που χρησιμοποιούνται σε search/lookup queries.
        /// Επιταχύνει ιδιαίτερα το LIKE-based filtering πελατών και τα joins με
        /// ClientId στους πίνακες Obligations/Documents. Idempotent (IF NOT EXISTS).
        /// </summary>
        private static void EnsureIndexes(SQLiteConnection connection)
        {
            var indexStatements = new[]
            {
                "CREATE INDEX IF NOT EXISTS idx_clients_name ON Clients(Name COLLATE NOCASE)",
                "CREATE INDEX IF NOT EXISTS idx_clients_afm ON Clients(AFM)",
                "CREATE INDEX IF NOT EXISTS idx_obligations_clientid ON Obligations(ClientId)",
                "CREATE INDEX IF NOT EXISTS idx_obligations_duedate ON Obligations(DueDate)",
                "CREATE INDEX IF NOT EXISTS idx_obligations_status ON Obligations(Status)",
                "CREATE INDEX IF NOT EXISTS idx_documents_clientid ON Documents(ClientId)",
            };

            foreach (var sql in indexStatements)
            {
                try
                {
                    using var cmd = new SQLiteCommand(sql, connection);
                    cmd.ExecuteNonQuery();
                }
                catch (Exception ex)
                {
                    AppLog.Warn("EnsureIndexes: failed to run '{Sql}': {Error}", sql, ex.Message);
                }
            }
        }

        private static void MigrateUsersTable(SQLiteConnection connection)
        {
            var newColumns = new[]
            {
                ("MustChangePassword", "INTEGER NOT NULL DEFAULT 0"),
                ("PasswordChangedAt", "DATETIME")
            };

            foreach (var (columnName, columnType) in newColumns)
            {
                try
                {
                    var checkQuery = $"SELECT COUNT(*) FROM pragma_table_info('Users') WHERE name='{columnName}'";
                    using var checkCommand = new SQLiteCommand(checkQuery, connection);
                    var exists = Convert.ToInt32(checkCommand.ExecuteScalar()) > 0;
                    if (!exists)
                    {
                        using var alterCommand = new SQLiteCommand(
                            $"ALTER TABLE Users ADD COLUMN {columnName} {columnType}", connection);
                        alterCommand.ExecuteNonQuery();
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Error(ex, "MigrateUsersTable: failed to add column {Column}", columnName);
                }
            }
        }

        private static void FlagDefaultPasswordUsers(SQLiteConnection connection)
        {
            try
            {
                const string query = "SELECT Id, PasswordHash FROM Users WHERE MustChangePassword = 0";
                using var command = new SQLiteCommand(query, connection);
                using var reader = command.ExecuteReader();

                var idsToFlag = new System.Collections.Generic.List<int>();
                while (reader.Read())
                {
                    var id = reader.GetInt32(0);
                    var hash = reader.GetString(1);
                    try
                    {
                        if (BCrypt.Net.BCrypt.Verify("admin123", hash))
                        {
                            idsToFlag.Add(id);
                        }
                    }
                    catch
                    {
                        // Μη έγκυρο hash — προσπερνάμε.
                    }
                }
                reader.Close();

                foreach (var id in idsToFlag)
                {
                    using var update = new SQLiteCommand(
                        "UPDATE Users SET MustChangePassword = 1 WHERE Id = @id", connection);
                    update.Parameters.AddWithValue("@id", id);
                    update.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "FlagDefaultPasswordUsers failed");
            }
        }

        private static void MigrateClientCredentialsToEncrypted(SQLiteConnection connection)
        {
            var passwordColumns = new[]
            {
                "TaxisPassword", "IntrastatPassword", "EstatePassword",
                "OAEEPassword", "OAEDPassword", "GEMHPassword", "KEAOPassword"
            };

            var protector = CredentialProtection.Protector;

            foreach (var col in passwordColumns)
            {
                try
                {
                    using var select = new SQLiteCommand(
                        $"SELECT Id, {col} FROM Clients WHERE {col} IS NOT NULL AND {col} != ''",
                        connection);

                    var updates = new System.Collections.Generic.List<(int id, string encrypted)>();
                    using (var reader = select.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var id = reader.GetInt32(0);
                            var value = reader.GetString(1);
                            if (protector.IsProtected(value))
                                continue;

                            try
                            {
                                var encrypted = protector.Protect(value);
                                if (!string.IsNullOrEmpty(encrypted))
                                    updates.Add((id, encrypted!));
                            }
                            catch (Exception ex)
                            {
                                AppLog.Error(ex, "MigrateCredentials: failed to encrypt {Column} for client {ClientId}", col, id);
                            }
                        }
                    }

                    foreach (var (id, encrypted) in updates)
                    {
                        using var update = new SQLiteCommand(
                            $"UPDATE Clients SET {col} = @v WHERE Id = @id", connection);
                        update.Parameters.AddWithValue("@v", encrypted);
                        update.Parameters.AddWithValue("@id", id);
                        update.ExecuteNonQuery();
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Error(ex, "MigrateCredentials: failed for column {Column}", col);
                }
            }
        }

        private static void MigrateClientsTable(SQLiteConnection connection)
        {
            // List of new columns to add
            var newColumns = new[]
            {
                ("Phone2", "TEXT"),
                ("Cellphone", "TEXT"),
                ("JobAddress", "TEXT"),
                ("JobCity", "TEXT"),
                ("JobPostcode", "TEXT"),
                ("HomeAddress", "TEXT"),
                ("HomeCity", "TEXT"),
                ("HomePostcode", "TEXT"),
                ("DOY", "TEXT"),
                ("Job", "TEXT"),
                ("AMKA", "TEXT"),
                ("IBAN", "TEXT"),
                ("Bank", "TEXT"),
                ("TaxisUsername", "TEXT"),
                ("TaxisPassword", "TEXT"),
                ("IntrastatUsername", "TEXT"),
                ("IntrastatPassword", "TEXT"),
                ("EstateUsername", "TEXT"),
                ("EstatePassword", "TEXT"),
                ("OAEEUsername", "TEXT"),
                ("OAEEPassword", "TEXT"),
                ("OAEDUsername", "TEXT"),
                ("OAEDPassword", "TEXT"),
                ("GEMHUsername", "TEXT"),
                ("GEMHPassword", "TEXT"),
                ("CloudUsername", "TEXT"),
                ("KEAOUsername", "TEXT"),
                ("KEAOPassword", "TEXT")
            };

            foreach (var (columnName, columnType) in newColumns)
            {
                try
                {
                    // Check if column exists
                    var checkColumnQuery = $"SELECT COUNT(*) FROM pragma_table_info('Clients') WHERE name='{columnName}'";
                    using var checkCommand = new SQLiteCommand(checkColumnQuery, connection);
                    var columnExists = Convert.ToInt32(checkCommand.ExecuteScalar()) > 0;

                    if (!columnExists)
                    {
                        // Add column
                        var alterQuery = $"ALTER TABLE Clients ADD COLUMN {columnName} {columnType}";
                        using var alterCommand = new SQLiteCommand(alterQuery, connection);
                        alterCommand.ExecuteNonQuery();
                    }
                }
                catch
                {
                    // Column might already exist or table doesn't exist yet, ignore
                }
            }

            // Migrate existing Address data to JobAddress if JobAddress is empty
            try
            {
                var migrateQuery = @"
                    UPDATE Clients 
                    SET JobAddress = Address 
                    WHERE (JobAddress IS NULL OR JobAddress = '') 
                    AND (Address IS NOT NULL AND Address != '')";
                using var migrateCommand = new SQLiteCommand(migrateQuery, connection);
                migrateCommand.ExecuteNonQuery();
            }
            catch
            {
                // Ignore errors
            }
        }
    }
}

