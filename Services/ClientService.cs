using System;
using System.Collections.Generic;
using System.Data.SQLite;
using Kronos.Models;

namespace Kronos.Services
{
    public class ClientService
    {
        private static ICredentialProtector Protector => CredentialProtection.Protector;

        /// <summary>
        /// Helper: κρυπτογραφεί το plaintext credential για αποθήκευση στη βάση.
        /// null/κενό → DBNull, ήδη κρυπτογραφημένο → παραμένει ως έχει.
        /// </summary>
        private static object EncParam(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return DBNull.Value;
            try
            {
                var encrypted = Protector.Protect(value);
                return string.IsNullOrEmpty(encrypted) ? (object)DBNull.Value : encrypted!;
            }
            catch
            {
                // Σε αποτυχία κρυπτογράφησης επιστρέφουμε DBNull αντί να αποθηκεύσουμε plaintext.
                return DBNull.Value;
            }
        }

        /// <summary>Helper: αποκρυπτογραφεί stored value από τη βάση.</summary>
        private static string? DecValue(string? stored)
        {
            return Protector.Unprotect(stored);
        }

        private const string SelectColumns = @"Id, Name, AFM, Email, Phone, Phone2, Cellphone,
            JobAddress, JobCity, JobPostcode, HomeAddress, HomeCity, HomePostcode,
            Address, DOY, Job, AMKA, IBAN, Bank,
            TaxisUsername, TaxisPassword, IntrastatUsername, IntrastatPassword,
            EstateUsername, EstatePassword, OAEEUsername, OAEEPassword,
            OAEDUsername, OAEDPassword, GEMHUsername, GEMHPassword,
            CloudUsername, KEAOUsername, KEAOPassword,
            Notes, CreatedAt";

        public static List<Client> GetAllClients()
        {
            var clients = new List<Client>();
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = $"SELECT {SelectColumns} FROM Clients ORDER BY Name COLLATE NOCASE";
            using var command = new SQLiteCommand(query, connection);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                clients.Add(ReadClientFromReader(reader));
            }

            return clients;
        }

        /// <summary>
        /// SQL-level LIKE search σε πολλαπλές στήλες (Name/AFM/Email/Phone/Cellphone/DOY).
        /// Χρησιμοποιεί prepared parameters (ασφαλές, χωρίς SQL injection) και
        /// προσαρτά wildcards server-side. Ο χρήστης μπορεί να περιλάβει δικά του
        /// <c>%</c>/<c>_</c> — τα escape-άρουμε ώστε να συμπεριφέρονται ως literals.
        /// Το <paramref name="limit"/> περιορίζει τα αποτελέσματα για γρήγορη απόκριση
        /// του UI ακόμα και σε βάσεις με δεκάδες χιλιάδες πελάτες.
        /// </summary>
        public static List<Client> SearchClients(string? searchTerm, int limit = 500)
        {
            var clients = new List<Client>();
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                // Κενό search → ίδια συμπεριφορά με GetAllClients (με limit).
                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();
                var queryAll = $"SELECT {SelectColumns} FROM Clients ORDER BY Name COLLATE NOCASE LIMIT @limit";
                using var cmd = new SQLiteCommand(queryAll, connection);
                cmd.Parameters.AddWithValue("@limit", Math.Max(1, limit));
                using var rdr = cmd.ExecuteReader();
                while (rdr.Read()) clients.Add(ReadClientFromReader(rdr));
                return clients;
            }

            using (var connection = new SQLiteConnection(DatabaseService.ConnectionString))
            {
                connection.Open();

                var pattern = SqlLikeEscaper.ToContainsPattern(searchTerm.Trim());

                // ESCAPE '\\' → επιτρέπει literal %/_ στον όρο αναζήτησης.
                // COLLATE NOCASE → case-insensitive, αλλά ο idx_clients_name καλύπτει το Name ειδικά.
                var query = $@"SELECT {SelectColumns} FROM Clients
                    WHERE Name      LIKE @q ESCAPE '\' COLLATE NOCASE
                       OR AFM       LIKE @q ESCAPE '\'
                       OR Email     LIKE @q ESCAPE '\' COLLATE NOCASE
                       OR Phone     LIKE @q ESCAPE '\'
                       OR Phone2    LIKE @q ESCAPE '\'
                       OR Cellphone LIKE @q ESCAPE '\'
                       OR DOY       LIKE @q ESCAPE '\' COLLATE NOCASE
                    ORDER BY Name COLLATE NOCASE
                    LIMIT @limit";
                using var command = new SQLiteCommand(query, connection);
                command.Parameters.AddWithValue("@q", pattern);
                command.Parameters.AddWithValue("@limit", Math.Max(1, limit));

                using var reader = command.ExecuteReader();
                while (reader.Read()) clients.Add(ReadClientFromReader(reader));
            }

            return clients;
        }

        /// <summary>
        /// Pagination helper: επιστρέφει τους πελάτες σε σελίδες των <paramref name="pageSize"/>
        /// εγγραφών, ξεκινώντας από offset <c>(pageIndex * pageSize)</c>.
        /// Συμβατό με προαιρετικό search term (ίδια σύνταξη με <see cref="SearchClients"/>).
        /// </summary>
        public static (List<Client> Items, int TotalCount) GetClientsPage(int pageIndex, int pageSize, string? searchTerm = null)
        {
            pageIndex = Math.Max(0, pageIndex);
            pageSize  = Math.Clamp(pageSize, 1, 10_000);

            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            string where = string.Empty;
            var hasSearch = !string.IsNullOrWhiteSpace(searchTerm);
            string? pattern = null;
            if (hasSearch)
            {
                pattern = SqlLikeEscaper.ToContainsPattern(searchTerm!.Trim());
                where = @"WHERE Name LIKE @q ESCAPE '\' COLLATE NOCASE
                         OR AFM LIKE @q ESCAPE '\'
                         OR Email LIKE @q ESCAPE '\' COLLATE NOCASE
                         OR Phone LIKE @q ESCAPE '\'
                         OR Phone2    LIKE @q ESCAPE '\'
                         OR Cellphone LIKE @q ESCAPE '\'
                         OR DOY       LIKE @q ESCAPE '\' COLLATE NOCASE";
            }

            int total;
            using (var countCmd = new SQLiteCommand($"SELECT COUNT(*) FROM Clients {where}", connection))
            {
                if (hasSearch) countCmd.Parameters.AddWithValue("@q", pattern);
                total = Convert.ToInt32(countCmd.ExecuteScalar());
            }

            var items = new List<Client>();
            var query = $@"SELECT {SelectColumns} FROM Clients {where}
                           ORDER BY Name COLLATE NOCASE
                           LIMIT @limit OFFSET @offset";
            using var cmd = new SQLiteCommand(query, connection);
            if (hasSearch) cmd.Parameters.AddWithValue("@q", pattern);
            cmd.Parameters.AddWithValue("@limit", pageSize);
            cmd.Parameters.AddWithValue("@offset", pageIndex * pageSize);

            using var reader = cmd.ExecuteReader();
            while (reader.Read()) items.Add(ReadClientFromReader(reader));

            return (items, total);
        }


        public static Client? GetClientById(int id)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"SELECT Id, Name, AFM, Email, Phone, Phone2, Cellphone, 
                         JobAddress, JobCity, JobPostcode, HomeAddress, HomeCity, HomePostcode, 
                         Address, DOY, Job, AMKA, IBAN, Bank, 
                         TaxisUsername, TaxisPassword, IntrastatUsername, IntrastatPassword,
                         EstateUsername, EstatePassword, OAEEUsername, OAEEPassword,
                         OAEDUsername, OAEDPassword, GEMHUsername, GEMHPassword,
                         CloudUsername, KEAOUsername, KEAOPassword,
                         Notes, CreatedAt 
                         FROM Clients WHERE Id = @id";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@id", id);
            using var reader = command.ExecuteReader();

            if (reader.Read())
            {
                return ReadClientFromReader(reader);
            }

            return null;
        }

        public static bool CreateClient(Client client)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"INSERT INTO Clients (Name, AFM, Email, Phone, Phone2, Cellphone, 
                         JobAddress, JobCity, JobPostcode, HomeAddress, HomeCity, HomePostcode, 
                         Address, DOY, Job, AMKA, IBAN, Bank, 
                         TaxisUsername, TaxisPassword, IntrastatUsername, IntrastatPassword,
                         EstateUsername, EstatePassword, OAEEUsername, OAEEPassword,
                         OAEDUsername, OAEDPassword, GEMHUsername, GEMHPassword,
                         CloudUsername, KEAOUsername, KEAOPassword, Notes) 
                         VALUES (@name, @afm, @email, @phone, @phone2, @cellphone, 
                         @jobAddress, @jobCity, @jobPostcode, @homeAddress, @homeCity, @homePostcode, 
                         @address, @doy, @job, @amka, @iban, @bank, 
                         @taxisUsername, @taxisPassword, @intrastatUsername, @intrastatPassword,
                         @estateUsername, @estatePassword, @oaeeUsername, @oaeePassword,
                         @oaedUsername, @oaedPassword, @gemhUsername, @gemhPassword,
                         @cloudUsername, @keaoUsername, @keaoPassword, @notes)";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@name", client.Name);
            command.Parameters.AddWithValue("@afm", client.AFM);
            command.Parameters.AddWithValue("@email", client.Email ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@phone", client.Phone ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@phone2", client.Phone2 ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@cellphone", client.Cellphone ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@jobAddress", client.JobAddress ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@jobCity", client.JobCity ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@jobPostcode", client.JobPostcode ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@homeAddress", client.HomeAddress ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@homeCity", client.HomeCity ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@homePostcode", client.HomePostcode ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@address", client.Address ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@doy", client.DOY ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@job", client.Job ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@amka", client.AMKA ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@iban", client.IBAN ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@bank", client.Bank ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@taxisUsername", client.TaxisUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@taxisPassword", EncParam(client.TaxisPassword));
            command.Parameters.AddWithValue("@intrastatUsername", client.IntrastatUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@intrastatPassword", EncParam(client.IntrastatPassword));
            command.Parameters.AddWithValue("@estateUsername", client.EstateUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@estatePassword", EncParam(client.EstatePassword));
            command.Parameters.AddWithValue("@oaeeUsername", client.OAEEUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@oaeePassword", EncParam(client.OAEEPassword));
            command.Parameters.AddWithValue("@oaedUsername", client.OAEDUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@oaedPassword", EncParam(client.OAEDPassword));
            command.Parameters.AddWithValue("@gemhUsername", client.GEMHUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@gemhPassword", EncParam(client.GEMHPassword));
            command.Parameters.AddWithValue("@cloudUsername", client.CloudUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@keaoUsername", client.KEAOUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@keaoPassword", EncParam(client.KEAOPassword));
            command.Parameters.AddWithValue("@notes", client.Notes ?? (object)DBNull.Value);

            try
            {
                command.ExecuteNonQuery();
                var newId = (int)connection.LastInsertRowId;
                AuditService.Log(AuditService.ActionCreate, "Client", newId,
                    $"name={client.Name};afm={client.AFM}");
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error creating client {Name} (AFM={Afm})", client.Name, client.AFM);
                return false;
            }
        }

        public static bool UpdateClient(Client client)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"UPDATE Clients SET Name = @name, AFM = @afm, Email = @email, 
                         Phone = @phone, Phone2 = @phone2, Cellphone = @cellphone,
                         JobAddress = @jobAddress, JobCity = @jobCity, JobPostcode = @jobPostcode,
                         HomeAddress = @homeAddress, HomeCity = @homeCity, HomePostcode = @homePostcode,
                         Address = @address, DOY = @doy, Job = @job, AMKA = @amka, IBAN = @iban, Bank = @bank, 
                         TaxisUsername = @taxisUsername, TaxisPassword = @taxisPassword,
                         IntrastatUsername = @intrastatUsername, IntrastatPassword = @intrastatPassword,
                         EstateUsername = @estateUsername, EstatePassword = @estatePassword,
                         OAEEUsername = @oaeeUsername, OAEEPassword = @oaeePassword,
                         OAEDUsername = @oaedUsername, OAEDPassword = @oaedPassword,
                         GEMHUsername = @gemhUsername, GEMHPassword = @gemhPassword,
                         CloudUsername = @cloudUsername, KEAOUsername = @keaoUsername, KEAOPassword = @keaoPassword,
                         Notes = @notes WHERE Id = @id";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@id", client.Id);
            command.Parameters.AddWithValue("@name", client.Name);
            command.Parameters.AddWithValue("@afm", client.AFM);
            command.Parameters.AddWithValue("@email", client.Email ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@phone", client.Phone ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@phone2", client.Phone2 ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@cellphone", client.Cellphone ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@jobAddress", client.JobAddress ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@jobCity", client.JobCity ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@jobPostcode", client.JobPostcode ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@homeAddress", client.HomeAddress ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@homeCity", client.HomeCity ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@homePostcode", client.HomePostcode ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@address", client.Address ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@doy", client.DOY ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@job", client.Job ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@amka", client.AMKA ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@iban", client.IBAN ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@bank", client.Bank ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@taxisUsername", client.TaxisUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@taxisPassword", EncParam(client.TaxisPassword));
            command.Parameters.AddWithValue("@intrastatUsername", client.IntrastatUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@intrastatPassword", EncParam(client.IntrastatPassword));
            command.Parameters.AddWithValue("@estateUsername", client.EstateUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@estatePassword", EncParam(client.EstatePassword));
            command.Parameters.AddWithValue("@oaeeUsername", client.OAEEUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@oaeePassword", EncParam(client.OAEEPassword));
            command.Parameters.AddWithValue("@oaedUsername", client.OAEDUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@oaedPassword", EncParam(client.OAEDPassword));
            command.Parameters.AddWithValue("@gemhUsername", client.GEMHUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@gemhPassword", EncParam(client.GEMHPassword));
            command.Parameters.AddWithValue("@cloudUsername", client.CloudUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@keaoUsername", client.KEAOUsername ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@keaoPassword", EncParam(client.KEAOPassword));
            command.Parameters.AddWithValue("@notes", client.Notes ?? (object)DBNull.Value);

            try
            {
                command.ExecuteNonQuery();
                AuditService.Log(AuditService.ActionUpdate, "Client", client.Id,
                    $"name={client.Name};afm={client.AFM}");
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error updating client {ClientId}", client.Id);
                return false;
            }
        }

        public static bool DeleteClient(int id)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = "DELETE FROM Clients WHERE Id = @id";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@id", id);

            try
            {
                command.ExecuteNonQuery();
                AuditService.Log(AuditService.ActionDelete, "Client", id);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error deleting client {ClientId}", id);
                return false;
            }
        }

        private static Client ReadClientFromReader(SQLiteDataReader reader)
        {
            try
            {
                // Helper method to safely read string values
                string? ReadString(string columnName)
                {
                    var ordinal = reader.GetOrdinal(columnName);
                    return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
                }
                
                return new Client
                {
                    Id = reader.GetInt32(reader.GetOrdinal("Id")),
                    Name = ReadString("Name") ?? string.Empty,
                    AFM = ReadString("AFM") ?? string.Empty,
                    Email = ReadString("Email"),
                    Phone = ReadString("Phone"),
                    Phone2 = ReadString("Phone2"),
                    Cellphone = ReadString("Cellphone"),
                    JobAddress = ReadString("JobAddress"),
                    JobCity = ReadString("JobCity"),
                    JobPostcode = ReadString("JobPostcode"),
                    HomeAddress = ReadString("HomeAddress"),
                    HomeCity = ReadString("HomeCity"),
                    HomePostcode = ReadString("HomePostcode"),
                    Address = ReadString("Address"),
                    DOY = ReadString("DOY"),
                    Job = ReadString("Job"),
                    AMKA = ReadString("AMKA"),
                    IBAN = ReadString("IBAN"),
                    Bank = ReadString("Bank"),
                    TaxisUsername = ReadString("TaxisUsername"),
                    TaxisPassword = DecValue(ReadString("TaxisPassword")),
                    IntrastatUsername = ReadString("IntrastatUsername"),
                    IntrastatPassword = DecValue(ReadString("IntrastatPassword")),
                    EstateUsername = ReadString("EstateUsername"),
                    EstatePassword = DecValue(ReadString("EstatePassword")),
                    OAEEUsername = ReadString("OAEEUsername"),
                    OAEEPassword = DecValue(ReadString("OAEEPassword")),
                    OAEDUsername = ReadString("OAEDUsername"),
                    OAEDPassword = DecValue(ReadString("OAEDPassword")),
                    GEMHUsername = ReadString("GEMHUsername"),
                    GEMHPassword = DecValue(ReadString("GEMHPassword")),
                    CloudUsername = ReadString("CloudUsername"),
                    KEAOUsername = ReadString("KEAOUsername"),
                    KEAOPassword = DecValue(ReadString("KEAOPassword")),
                    Notes = ReadString("Notes"),
                    CreatedAt = reader.IsDBNull(reader.GetOrdinal("CreatedAt")) 
                        ? DateTime.Now 
                        : reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                };
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error reading client from reader");
                throw;
            }
        }
    }
}

