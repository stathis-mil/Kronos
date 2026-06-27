using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kronos.Models;

namespace Kronos.Services
{
    public class MigrationService
    {
        // Get the project root directory (parent of bin/Debug)
        private static string GetProjectRoot()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            // If we're in bin/Debug/net8.0-windows, go up 3 levels
            if (baseDir.Contains("bin\\Debug") || baseDir.Contains("bin/Debug"))
            {
                return Path.GetFullPath(Path.Combine(baseDir, "..", "..", ".."));
            }
            // Otherwise assume we're in the project root
            return baseDir;
        }

        private static string TaxFolderPath = Path.Combine(GetProjectRoot(), "Tax");

        public static MigrationResult MigrateAll()
        {
            var result = new MigrationResult();
            
            // Clear temp cache
            MigrationCache.TempValuesStrings.Clear();

            try
            {
                if (!Directory.Exists(TaxFolderPath))
                {
                    result.Errors.Add($"Ο φάκελος Tax δεν βρέθηκε: {TaxFolderPath}");
                    return result;
                }

                // Migrate Users
                result.UsersMigrated = MigrateUsers();
                result.Messages.Add($"Μεταφέρθηκαν {result.UsersMigrated} χρήστες");

                // Migrate Clients (PARTY)
                MigrationCache.ErrorList.Clear();
                result.ClientsMigrated = MigrateClients();
                result.Messages.Add($"Μεταφέρθηκαν {result.ClientsMigrated} πελάτες");
                if (!string.IsNullOrWhiteSpace(MigrationCache.LastMigrationStats))
                {
                    result.Messages.Add(MigrationCache.LastMigrationStats);
                }
                
                // Migrate Emails from PARTY_DT
                var emailsMigrated = MigrateEmailsFromPartyDT();
                if (emailsMigrated > 0)
                {
                    result.Messages.Add($"Ενημερώθηκαν {emailsMigrated} email addresses από PARTY_DT");
                }
                // Add error details if any
                if (MigrationCache.ErrorList.Count > 0)
                {
                    result.Messages.Add($"Σφάλματα: {MigrationCache.ErrorList.Count} total");
                    foreach (var err in MigrationCache.ErrorList.Take(3))
                    {
                        result.Errors.Add(err);
                    }
                    if (MigrationCache.ErrorList.Count > 3)
                    {
                        result.Errors.Add($"... και {MigrationCache.ErrorList.Count - 3} ακόμα σφάλματα");
                    }
                }

                // Migrate Obligations (από DOCUMENTS που έχουν OBLIGATION_ID)
                result.ObligationsMigrated = MigrateObligations();
                result.Messages.Add($"Μεταφέρθηκαν {result.ObligationsMigrated} υποχρεώσεις");

                // Migrate Documents
                result.DocumentsMigrated = MigrateDocuments();
                result.Messages.Add($"Μεταφέρθηκαν {result.DocumentsMigrated} έγγραφα");

                // Migrate all other tables using universal migration
                result.Messages.Add("\n=== Migration άλλων πινάκων ===");
                var allTables = TableComparisonService.CompareTables();
                var tablesToMigrate = allTables.OnlyInTax
                    .Where(t => !new[] { "PARTY", "USERS", "DOCUMENTS", "OBLIGATIONS" }
                        .Contains(t, StringComparer.OrdinalIgnoreCase))
                    .Take(50) // Limit to first 50 to avoid timeout
                    .ToList();

                int totalMigrated = 0;
                foreach (var table in tablesToMigrate)
                {
                    try
                    {
                        var stats = UniversalMigrationService.MigrateTable(table);
                        if (stats.Success && stats.Migrated > 0)
                        {
                            totalMigrated += stats.Migrated;
                            result.Messages.Add($"{table}: {stats.Migrated} rows");
                        }
                    }
                    catch (Exception ex)
                    {
                        result.Messages.Add($"{table}: Error - {ex.Message}");
                    }
                }
                result.Messages.Add($"Σύνολο: {totalMigrated} rows από άλλους πίνακες");

                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Errors.Add($"Σφάλμα κατά τη migration: {ex.Message}");
                result.Success = false;
            }

            return result;
        }

        private static int MigrateUsers()
        {
            var sqlFile = Path.Combine(TaxFolderPath, "dbo.USERS.Table.sql");
            if (!File.Exists(sqlFile))
            {
                System.Diagnostics.Debug.WriteLine($"USERS file not found: {sqlFile}");
                return 0;
            }

            var content = File.ReadAllText(sqlFile, System.Text.Encoding.UTF8);
            System.Diagnostics.Debug.WriteLine($"USERS file size: {content.Length} chars");
            
            // Better pattern that handles multi-line VALUES
            var insertPattern = @"INSERT\s+\[dbo\]\.\[USERS\]\s*\([^)]+\)\s*VALUES\s*\(([\s\S]+?)\)\s*(?:GO|$)";
            var matches = Regex.Matches(content, insertPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
            
            System.Diagnostics.Debug.WriteLine($"Found {matches.Count} USERS INSERT statements");

            int count = 0;
            foreach (Match match in matches)
            {
                try
                {
                    var values = ParseInsertValues(match.Groups[1].Value);
                    if (values.Count >= 3)
                    {
                        var username = CleanValue(values[1]);
                        var password = CleanValue(values[2]);
                        var name = values.Count > 4 ? CleanValue(values[4]) : username;
                        var email = values.Count > 6 ? CleanValue(values[6]) : null;
                        var role = "accountant"; // Default role

                        // Skip if username already exists
                        using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                        connection.Open();
                        var checkQuery = "SELECT COUNT(*) FROM Users WHERE Username = @username";
                        using (var checkCommand = new SQLiteCommand(checkQuery, connection))
                        {
                            checkCommand.Parameters.AddWithValue("@username", username);
                            var exists = Convert.ToInt32(checkCommand.ExecuteScalar()) > 0;
                            if (exists) continue;
                        }

                        // Hash password (αν είναι plain text ή encoded, προσπαθούμε να το αποκωδικοποιήσουμε)
                        string passwordHash;
                        if (password.StartsWith("gVJblc7qhNA=") || password.Length < 20)
                        {
                            // Default password για admin
                            passwordHash = BCrypt.Net.BCrypt.HashPassword("admin123");
                        }
                        else
                        {
                            passwordHash = BCrypt.Net.BCrypt.HashPassword(password);
                        }

                        var insertQuery = "INSERT INTO Users (Username, PasswordHash, Role) VALUES (@username, @passwordHash, @role)";
                        using var insertCommand = new SQLiteCommand(insertQuery, connection);
                        insertCommand.Parameters.AddWithValue("@username", username);
                        insertCommand.Parameters.AddWithValue("@passwordHash", passwordHash);
                        insertCommand.Parameters.AddWithValue("@role", role);
                        insertCommand.ExecuteNonQuery();

                        count++;
                    }
                }
                catch (Exception ex)
                {
                    // Log error but continue
                    System.Diagnostics.Debug.WriteLine($"Error migrating user: {ex.Message}");
                }
            }

            return count;
        }

        private static int MigrateClients()
        {
            var sqlFile = Path.Combine(TaxFolderPath, "dbo.PARTY.Table.sql");
            if (!File.Exists(sqlFile))
            {
                return 0;
            }

            var content = File.ReadAllText(sqlFile);
            var valuesStrings = new List<string>();
            
            // Split by INSERT statements first
            var insertStatements = Regex.Split(content, @"INSERT\s+\[dbo\]\.\[PARTY\]", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            
            foreach (var statement in insertStatements.Skip(1)) // Skip first empty part
            {
                // Find VALUES keyword in the statement
                var valuesIndex = statement.IndexOf("VALUES", StringComparison.OrdinalIgnoreCase);
                if (valuesIndex < 0) continue;
                
                // Get everything after VALUES
                var afterValues = statement.Substring(valuesIndex + 6); // "VALUES".Length = 6
                
                // Find the opening parenthesis after VALUES (skip any whitespace)
                var openParenIndex = -1;
                for (int i = 0; i < afterValues.Length; i++)
                {
                    if (afterValues[i] == '(')
                    {
                        openParenIndex = i;
                        break;
                    }
                    if (!char.IsWhiteSpace(afterValues[i]) && afterValues[i] != '\r' && afterValues[i] != '\n')
                    {
                        break; // Found non-whitespace before opening paren, skip this statement
                    }
                }
                
                if (openParenIndex < 0) continue;
                
                // Now find the matching closing parenthesis
                var parenCount = 0;
                var valuesBuilder = new System.Text.StringBuilder();
                var foundOpening = false;
                
                for (int i = openParenIndex; i < afterValues.Length; i++)
                {
                    var c = afterValues[i];
                    
                    if (c == '(')
                    {
                        parenCount++;
                        foundOpening = true;
                        if (parenCount > 1) // Don't include the outer opening paren
                        {
                            valuesBuilder.Append(c);
                        }
                    }
                    else if (c == ')')
                    {
                        parenCount--;
                        if (parenCount == 0)
                        {
                            // Found the matching closing paren - we're done
                            break;
                        }
                        else
                        {
                            valuesBuilder.Append(c);
                        }
                    }
                    else if (foundOpening)
                    {
                        valuesBuilder.Append(c);
                    }
                }
                
                var valuesStr = valuesBuilder.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(valuesStr))
                {
                    valuesStrings.Add(valuesStr);
                }
            }
            
            MigrationCache.TempValuesStrings = valuesStrings;
            
            // Debug: Log how many VALUES we found
            System.Diagnostics.Debug.WriteLine($"Found {valuesStrings.Count} PARTY INSERT statements");

            int count = 0;
            int skipped = 0;
            int skippedNoAFM = 0;
            int skippedTooFewFields = 0;
            int errors = 0;
            var clientMap = new Dictionary<int, int>(); // Old ID -> New ID

            // Create log file for debugging
            var logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "migration_debug.log");
            var logBuilder = new System.Text.StringBuilder();
            logBuilder.AppendLine($"=== Migration Debug Log - {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
            logBuilder.AppendLine($"Total INSERT statements found: {valuesStrings.Count}");
            logBuilder.AppendLine();

            for (int i = 0; i < valuesStrings.Count; i++)
            {
                int? oldId = null;
                try
                {
                    var valuesString = valuesStrings[i];
                    var values = ParseInsertValues(valuesString);
                    
                    // Debug first few
                    if (i < 3)
                    {
                        System.Diagnostics.Debug.WriteLine($"Client {i}: Parsed {values.Count} fields");
                        if (values.Count > 64)
                        {
                            System.Diagnostics.Debug.WriteLine($"  AFM (8): {(values.Count > 8 ? values[8] : "N/A")}");
                            System.Diagnostics.Debug.WriteLine($"  DOY (10): {(values.Count > 10 ? values[10] : "N/A")}");
                            System.Diagnostics.Debug.WriteLine($"  Job (9): {(values.Count > 9 ? values[9] : "N/A")}");
                            System.Diagnostics.Debug.WriteLine($"  AMKA (64): {(values.Count > 64 ? values[64] : "N/A")}");
                            System.Diagnostics.Debug.WriteLine($"  BANK (75): {(values.Count > 75 ? values[75] : "N/A")}");
                            System.Diagnostics.Debug.WriteLine($"  IBAN (76): {(values.Count > 76 ? values[76] : "N/A")}");
                            System.Diagnostics.Debug.WriteLine($"  Cellphone (55): {(values.Count > 55 ? values[55] : "N/A")}");
                        }
                    }
                    
                    // We need at least 9 fields (0-8) to get F_AFM
                    if (values.Count < 9)
                    {
                        skippedTooFewFields++;
                        skipped++;
                        if (i < 3)
                        {
                            System.Diagnostics.Debug.WriteLine($"  Skipped: Only {values.Count} fields (need at least 9)");
                        }
                        continue;
                    }

                    oldId = int.Parse(CleanValue(values[0]));
                    if (!oldId.HasValue) continue;
                    
                    // F_AFM is at index 8 in VALUES (0:ID, 1:F_CODE, 2:F_SURNAME_A, 3:F_SURNAME_B, 4:F_NAME, 5:F_FATHERS_SURNAME, 6:F_FATHERS_NAME, 7:F_TITLE, 8:F_AFM)
                    var afm = values.Count > 8 ? CleanValue(values[8]) : null;
                    // F_NAME is at index 4, F_SURNAME_A at index 2, F_SURNAME_B at index 3, F_TITLE at index 7
                    var name = BuildClientName(values);
                    var email = (string?)null; // No email field in PARTY table
                    
                    // Job fields: F_JOB (9), F_DOY (10), F_JOB_ADDRESS (14), F_JOB_CITY (15), F_JOB_POSTCODE (18), F_JOB_PHONE1 (19), F_JOB_PHONE2 (20)
                    var job = values.Count > 9 ? CleanValue(values[9]) : null;
                    // F_DOY is int, so it might be a number without quotes - convert to string
                    var doyRaw = values.Count > 10 ? values[10].Trim() : null;
                    var doy = string.IsNullOrWhiteSpace(doyRaw) || doyRaw == "NULL" || doyRaw == "0" ? null : doyRaw;
                    var jobAddress = values.Count > 14 ? CleanValue(values[14]) : null;
                    var jobCity = values.Count > 15 ? CleanValue(values[15]) : null;
                    var jobPostcode = values.Count > 18 ? CleanValue(values[18]) : null;
                    var jobPhone1 = values.Count > 19 ? CleanValue(values[19]) : null;
                    var jobPhone2 = values.Count > 20 ? CleanValue(values[20]) : null;
                    
                    // Home fields: F_HOME_ADDRESS (22), F_HOME_CITY (23), F_HOME_POSTCODE (26), F_HOME_PHONE1 (27), F_HOME_PHONE2 (28), F_HOME_CELLPHONE (55)
                    var homeAddress = values.Count > 22 ? CleanValue(values[22]) : null;
                    var homeCity = values.Count > 23 ? CleanValue(values[23]) : null;
                    var homePostcode = values.Count > 26 ? CleanValue(values[26]) : null;
                    var homePhone1 = values.Count > 27 ? CleanValue(values[27]) : null;
                    var homePhone2 = values.Count > 28 ? CleanValue(values[28]) : null;
                    var cellphone = values.Count > 55 ? CleanValue(values[55]) : null; // Fixed: F_HOME_CELLPHONE is at index 55, not 44
                    
                    // Phone: prefer Job Phone1, fallback to Home Phone1
                    var phone = jobPhone1 ?? homePhone1;
                    
                    // Address: prefer Job Address, fallback to Home Address (for backward compatibility)
                    var address = jobAddress ?? homeAddress;
                    
                    // Additional fields: F_NOTES (33), F_AMKA (64), F_BANK (75), F_IBAN (76)
                    // Correct indices based on INSERT statement column order
                    var notes = values.Count > 33 ? CleanValue(values[33]) : null;
                    var amka = values.Count > 64 ? CleanValue(values[64]) : null; // F_AMKA is at index 64
                    var bank = values.Count > 75 ? CleanValue(values[75]) : null; // F_BANK is at index 75, not 84
                    var iban = values.Count > 76 ? CleanValue(values[76]) : null; // F_IBAN is at index 76, not 85
                    
                    // Electronic Services Credentials
                    var taxisUsername = values.Count > 47 ? CleanValue(values[47]) : null; // TAXIS_USERNAME is at index 47
                    var taxisPassword = values.Count > 48 ? CleanValue(values[48]) : null; // TAXIS_PASSWORD is at index 48
                    var intrastatUsername = values.Count > 52 ? CleanValue(values[52]) : null; // F_INTRASTAT_USRNAME is at index 52
                    var intrastatPassword = values.Count > 51 ? CleanValue(values[51]) : null; // F_INTRASTAT_PWRD is at index 51
                    var estateUsername = values.Count > 54 ? CleanValue(values[54]) : null; // F_ESTATE_USRNAME is at index 54
                    var estatePassword = values.Count > 53 ? CleanValue(values[53]) : null; // F_ESTATE_PWRD is at index 53
                    var oaeeUsername = values.Count > 72 ? CleanValue(values[72]) : null; // F_OAEE_USRNAME is at index 72
                    var oaeePassword = values.Count > 73 ? CleanValue(values[73]) : null; // F_OAEE_PWRD is at index 73
                    var oaedUsername = values.Count > 86 ? CleanValue(values[86]) : null; // F_OAED_USERNAME is at index 86
                    var oaedPassword = values.Count > 87 ? CleanValue(values[87]) : null; // F_OAED_PSWD is at index 87
                    var gemhUsername = values.Count > 88 ? CleanValue(values[88]) : null; // F_GEMH_USERNAME is at index 88
                    var gemhPassword = values.Count > 89 ? CleanValue(values[89]) : null; // F_GEMH_PWRD is at index 89
                    var cloudUsername = values.Count > 95 ? CleanValue(values[95]) : null; // F_CLOUD_USERNAME is at index 95
                    var keaoUsername = values.Count > 97 ? CleanValue(values[97]) : null; // F_KEAO_USERNAME is at index 97
                    var keaoPassword = values.Count > 98 ? CleanValue(values[98]) : null; // F_KEAO_PSWD is at index 98

                    if (string.IsNullOrWhiteSpace(afm))
                    {
                        skippedNoAFM++;
                        skipped++;
                        continue;
                    }

                    // If name is empty, use AFM as name
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        name = $"Πελάτης {afm}";
                    }

                    // Check if AFM already exists
                    using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                    connection.Open();
                    var checkQuery = "SELECT Id FROM Clients WHERE AFM = @afm LIMIT 1";
                    int? existingClientId = null;
                    using (var checkCommand = new SQLiteCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@afm", afm);
                        using var reader = checkCommand.ExecuteReader();
                        if (reader.Read())
                        {
                            existingClientId = reader.GetInt32(0);
                        }
                    }

                    var client = new Client
                    {
                        AFM = afm,
                        Name = name,
                        Email = string.IsNullOrWhiteSpace(email) ? null : email,
                        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone,
                        Phone2 = string.IsNullOrWhiteSpace(jobPhone2 ?? homePhone2) ? null : (jobPhone2 ?? homePhone2),
                        Cellphone = string.IsNullOrWhiteSpace(cellphone) ? null : cellphone,
                        JobAddress = string.IsNullOrWhiteSpace(jobAddress) ? null : jobAddress,
                        JobCity = string.IsNullOrWhiteSpace(jobCity) ? null : jobCity,
                        JobPostcode = string.IsNullOrWhiteSpace(jobPostcode) ? null : jobPostcode,
                        HomeAddress = string.IsNullOrWhiteSpace(homeAddress) ? null : homeAddress,
                        HomeCity = string.IsNullOrWhiteSpace(homeCity) ? null : homeCity,
                        HomePostcode = string.IsNullOrWhiteSpace(homePostcode) ? null : homePostcode,
                        Address = string.IsNullOrWhiteSpace(address) ? null : address, // For backward compatibility
                        DOY = string.IsNullOrWhiteSpace(doy) ? null : doy,
                        Job = string.IsNullOrWhiteSpace(job) ? null : job,
                        AMKA = string.IsNullOrWhiteSpace(amka) ? null : amka,
                        IBAN = string.IsNullOrWhiteSpace(iban) ? null : iban,
                        Bank = string.IsNullOrWhiteSpace(bank) ? null : bank,
                        TaxisUsername = string.IsNullOrWhiteSpace(taxisUsername) ? null : taxisUsername,
                        TaxisPassword = string.IsNullOrWhiteSpace(taxisPassword) ? null : taxisPassword,
                        IntrastatUsername = string.IsNullOrWhiteSpace(intrastatUsername) ? null : intrastatUsername,
                        IntrastatPassword = string.IsNullOrWhiteSpace(intrastatPassword) ? null : intrastatPassword,
                        EstateUsername = string.IsNullOrWhiteSpace(estateUsername) ? null : estateUsername,
                        EstatePassword = string.IsNullOrWhiteSpace(estatePassword) ? null : estatePassword,
                        OAEEUsername = string.IsNullOrWhiteSpace(oaeeUsername) ? null : oaeeUsername,
                        OAEEPassword = string.IsNullOrWhiteSpace(oaeePassword) ? null : oaeePassword,
                        OAEDUsername = string.IsNullOrWhiteSpace(oaedUsername) ? null : oaedUsername,
                        OAEDPassword = string.IsNullOrWhiteSpace(oaedPassword) ? null : oaedPassword,
                        GEMHUsername = string.IsNullOrWhiteSpace(gemhUsername) ? null : gemhUsername,
                        GEMHPassword = string.IsNullOrWhiteSpace(gemhPassword) ? null : gemhPassword,
                        CloudUsername = string.IsNullOrWhiteSpace(cloudUsername) ? null : cloudUsername,
                        KEAOUsername = string.IsNullOrWhiteSpace(keaoUsername) ? null : keaoUsername,
                        KEAOPassword = string.IsNullOrWhiteSpace(keaoPassword) ? null : keaoPassword,
                        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes
                    };

                    // Debug: Log what we're about to save (first 5 clients)
                    if (i < 5)
                    {
                        var debugMsg = $"\n=== Client {i} (AFM: {afm}) ===" +
                            $"\n  Values count: {values.Count}" +
                            $"\n  DOY: '{doy}' (raw: '{doyRaw}')" +
                            $"\n  Job: '{job}'" +
                            $"\n  AMKA: '{amka}'" +
                            $"\n  IBAN: '{iban}'" +
                            $"\n  Bank: '{bank}'" +
                            $"\n  JobAddress: '{jobAddress}'" +
                            $"\n  HomeAddress: '{homeAddress}'" +
                            $"\n  Phone: '{phone}'" +
                            $"\n  Phone2: '{jobPhone2 ?? homePhone2}'" +
                            $"\n  Cellphone: '{cellphone}'";
                        
                        System.Diagnostics.Debug.WriteLine(debugMsg);
                        logBuilder.AppendLine(debugMsg);
                    }

                    bool success = false;
                    if (existingClientId.HasValue)
                    {
                        // Update existing client with data from TaxSystem
                        client.Id = existingClientId.Value;
                        var updateMsg = $"\n=== Updating Client {i} (AFM: {afm}, ID: {existingClientId.Value}) ===" +
                            $"\n  DOY: '{client.DOY}'" +
                            $"\n  Job: '{client.Job}'" +
                            $"\n  AMKA: '{client.AMKA}'" +
                            $"\n  IBAN: '{client.IBAN}'" +
                            $"\n  Bank: '{client.Bank}'" +
                            $"\n  JobAddress: '{client.JobAddress}'" +
                            $"\n  HomeAddress: '{client.HomeAddress}'";
                        System.Diagnostics.Debug.WriteLine(updateMsg);
                        logBuilder.AppendLine(updateMsg);
                        
                        success = ClientService.UpdateClient(client);
                        if (success && oldId.HasValue)
                        {
                            clientMap[oldId.Value] = existingClientId.Value;
                            count++; // Count as migrated (updated)
                            var successMsg = $"✓ Successfully updated client: AFM={afm}, Name={name}";
                            System.Diagnostics.Debug.WriteLine(successMsg);
                            logBuilder.AppendLine(successMsg);
                        }
                        else
                        {
                            errors++;
                            var errorMsg = $"✗ Failed to update existing client: AFM={afm}, Name={name}";
                            System.Diagnostics.Debug.WriteLine(errorMsg);
                            logBuilder.AppendLine(errorMsg);
                        }
                    }
                    else
                    {
                        // Create new client
                        success = ClientService.CreateClient(client);
                        if (success)
                        {
                            // Get the new ID
                            var newClient = ClientService.GetAllClients().FirstOrDefault(c => c.AFM == afm);
                            if (newClient != null && oldId.HasValue)
                            {
                                clientMap[oldId.Value] = newClient.Id;
                                count++;
                            }
                        }
                        else
                        {
                            errors++;
                            System.Diagnostics.Debug.WriteLine($"Failed to create client: AFM={afm}, Name={name}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    errors++;
                    var oldIdStr = oldId?.ToString() ?? "unknown";
                    var errorMsg = $"Error migrating client (ID: {oldIdStr}): {ex.Message}";
                    if (ex.InnerException != null)
                    {
                        errorMsg += $" | Inner: {ex.InnerException.Message}";
                    }
                    System.Diagnostics.Debug.WriteLine(errorMsg);
                    System.Diagnostics.Debug.WriteLine($"Stack: {ex.StackTrace}");
                    if (MigrationCache.ErrorList.Count < 5) // Keep only first 5 errors
                    {
                        MigrationCache.ErrorList.Add(errorMsg);
                    }
                }
            }

            // Store mapping for later use
            MigrationCache.PartyIdMapping = clientMap;
            var stats = $"Clients: {count} migrated/updated, {skipped} skipped ({skippedTooFewFields} too few fields, {skippedNoAFM} no AFM), {errors} errors";
            MigrationCache.LastMigrationStats = stats;
            
            // Write log file
            logBuilder.AppendLine();
            logBuilder.AppendLine($"=== Migration Summary ===");
            logBuilder.AppendLine(stats);
            try
            {
                File.WriteAllText(logPath, logBuilder.ToString());
                System.Diagnostics.Debug.WriteLine($"Migration debug log saved to: {logPath}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to write log file: {ex.Message}");
            }
            
            return count;
        }

        private static int MigrateEmailsFromPartyDT()
        {
            var sqlFile = Path.Combine(TaxFolderPath, "dbo.PARTY_DT.Table.sql");
            if (!File.Exists(sqlFile))
            {
                System.Diagnostics.Debug.WriteLine("PARTY_DT.Table.sql file not found, skipping email migration");
                return 0;
            }

            try
            {
                var content = File.ReadAllText(sqlFile, System.Text.Encoding.UTF8);
                
                // Dictionary: PARTY_ID -> (Year, Email) - keep the latest year's email
                var partyEmails = new Dictionary<int, (int Year, string Email)>();
                
                // Find all INSERT statements
                var insertPattern = @"INSERT\s+\[dbo\]\.\[PARTY_DT\]\s*\([^)]+\)\s*VALUES\s*\(([^)]+)\)";
                var matches = Regex.Matches(content, insertPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
                
                foreach (Match match in matches)
                {
                    var valuesString = match.Groups[1].Value;
                    var values = ParseInsertValues(valuesString);
                    
                    // PARTY_DT structure: PARTY_ID (0), F_YEAR (1), F_NOTES (2), F_DEADLINE (3), F_STATUS (4), 
                    // F_KAD_ID (5), F_KAD_DESCR (6), F_BOOKS (7), F_EMAIL (8), ...
                    if (values.Count < 9) continue;
                    
                    var partyIdStr = CleanValue(values[0]);
                    var yearStr = CleanValue(values[1]);
                    var email = CleanValue(values[8]);
                    
                    if (string.IsNullOrWhiteSpace(partyIdStr) || string.IsNullOrWhiteSpace(email) || email == "NULL")
                        continue;
                    
                    if (!int.TryParse(partyIdStr, out int partyId))
                        continue;
                    
                    if (!int.TryParse(yearStr, out int year))
                        continue;
                    
                    // Keep the email from the latest year, or update if this year is newer
                    if (!partyEmails.ContainsKey(partyId) || partyEmails[partyId].Year < year)
                    {
                        partyEmails[partyId] = (year, email);
                    }
                }
                
                // Now update clients with emails using the PARTY_ID mapping
                int updated = 0;
                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();
                
                foreach (var kvp in partyEmails)
                {
                    var oldPartyId = kvp.Key;
                    var email = kvp.Value.Email;
                    
                    // Find the new client ID using the mapping
                    if (MigrationCache.PartyIdMapping.ContainsKey(oldPartyId))
                    {
                        var newClientId = MigrationCache.PartyIdMapping[oldPartyId];
                        var client = ClientService.GetClientById(newClientId);
                        
                        if (client != null && string.IsNullOrWhiteSpace(client.Email))
                        {
                            client.Email = email;
                            if (ClientService.UpdateClient(client))
                            {
                                updated++;
                                System.Diagnostics.Debug.WriteLine($"Updated email for client ID {newClientId} (old PARTY_ID: {oldPartyId}): {email}");
                            }
                        }
                    }
                }
                
                System.Diagnostics.Debug.WriteLine($"Migrated {updated} email addresses from PARTY_DT");
                return updated;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error migrating emails from PARTY_DT: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Stack trace: {ex.StackTrace}");
                return 0;
            }
        }

        private static int MigrateObligations()
        {
            var sqlFile = Path.Combine(TaxFolderPath, "dbo.DOCUMENTS.Table.sql");
            if (!File.Exists(sqlFile))
            {
                System.Diagnostics.Debug.WriteLine($"DOCUMENTS file not found: {sqlFile}");
                return 0;
            }

            var content = File.ReadAllText(sqlFile, System.Text.Encoding.UTF8);
            System.Diagnostics.Debug.WriteLine($"DOCUMENTS file size: {content.Length} chars");
            
            // Better pattern that handles multi-line VALUES
            var insertPattern = @"INSERT\s+\[dbo\]\.\[DOCUMENTS\]\s*\([^)]+\)\s*VALUES\s*\(([\s\S]+?)\)\s*(?:GO|$)";
            var matches = Regex.Matches(content, insertPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
            
            System.Diagnostics.Debug.WriteLine($"Found {matches.Count} DOCUMENTS INSERT statements");

            // Load obligation descriptions
            var obligationDescriptions = LoadObligationDescriptions();

            int count = 0;
            foreach (Match match in matches)
            {
                try
                {
                    var values = ParseInsertValues(match.Groups[1].Value);
                    if (values.Count < 10) continue;

                    var partyId = int.Parse(CleanValue(values[1])); // PARTY_ID
                    var obligationId = values.Count > 28 ? ParseNullableInt(CleanValue(values[28])) : null; // OBLIGATION_ID
                    var dateCreated = values.Count > 18 ? ParseNullableDateTime(CleanValue(values[18])) : null; // DATE_CREATED
                    var comments = values.Count > 5 ? CleanValue(values[5]) : null; // COMMENTS

                    if (!obligationId.HasValue)
                    {
                        continue; // Skip if no obligation ID
                    }
                    
                    if (!MigrationCache.PartyIdMapping.ContainsKey(partyId))
                    {
                        System.Diagnostics.Debug.WriteLine($"Party ID {partyId} not found in mapping (client not migrated)");
                        continue;
                    }

                    var newClientId = MigrationCache.PartyIdMapping[partyId];
                    var obligationDesc = obligationDescriptions.ContainsKey(obligationId.Value) 
                        ? obligationDescriptions[obligationId.Value] 
                        : "Άλλο";

                    var category = MapObligationToCategory(obligationDesc);
                    var dueDate = dateCreated ?? DateTime.Now.AddDays(30);

                    var obligation = new Obligation
                    {
                        ClientId = newClientId,
                        Title = obligationDesc,
                        Category = category,
                        DueDate = dueDate,
                        Status = "pending",
                        Notes = comments
                    };

                    if (ObligationsService.CreateObligation(obligation))
                    {
                        count++;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error migrating obligation: {ex.Message}");
                }
            }

            return count;
        }

        private static int MigrateDocuments()
        {
            var sqlFile = Path.Combine(TaxFolderPath, "dbo.DOCUMENTS.Table.sql");
            if (!File.Exists(sqlFile))
            {
                System.Diagnostics.Debug.WriteLine($"DOCUMENTS file not found: {sqlFile}");
                return 0;
            }

            var content = File.ReadAllText(sqlFile, System.Text.Encoding.UTF8);
            System.Diagnostics.Debug.WriteLine($"DOCUMENTS file size: {content.Length} chars");
            
            // Better pattern that handles multi-line VALUES
            var insertPattern = @"INSERT\s+\[dbo\]\.\[DOCUMENTS\]\s*\([^)]+\)\s*VALUES\s*\(([\s\S]+?)\)\s*(?:GO|$)";
            var matches = Regex.Matches(content, insertPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
            
            System.Diagnostics.Debug.WriteLine($"Found {matches.Count} DOCUMENTS INSERT statements");

            int count = 0;
            foreach (Match match in matches)
            {
                try
                {
                    var values = ParseInsertValues(match.Groups[1].Value);
                    if (values.Count < 10) continue;

                    var partyId = int.Parse(CleanValue(values[1])); // PARTY_ID
                    var customFilename = values.Count > 25 ? CleanValue(values[25]) : null; // CUSTOM_FILENAME
                    var customFile = values.Count > 24 ? CleanValue(values[24]) : null; // CUSTOM_FILE (binary)
                    var dateCreated = values.Count > 18 ? ParseNullableDateTime(CleanValue(values[18])) : null; // DATE_CREATED
                    var comments = values.Count > 5 ? CleanValue(values[5]) : null; // COMMENTS

                    if (!MigrationCache.PartyIdMapping.ContainsKey(partyId))
                    {
                        System.Diagnostics.Debug.WriteLine($"Party ID {partyId} not found in mapping for document (client not migrated)");
                        continue;
                    }

                    var newClientId = MigrationCache.PartyIdMapping[partyId];

                    // Αν υπάρχει custom file, αποθηκεύουμε το filename
                    if (!string.IsNullOrWhiteSpace(customFilename))
                    {
                        // Δημιουργούμε ένα placeholder file path
                        var fileName = customFilename;
                        var filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Documents", newClientId.ToString(), fileName);

                        // Δημιουργούμε το directory αν δεν υπάρχει
                        var dir = Path.GetDirectoryName(filePath);
                        if (!Directory.Exists(dir))
                        {
                            Directory.CreateDirectory(dir!);
                        }

                        // Αν υπάρχει binary data, το αποθηκεύουμε
                        if (!string.IsNullOrWhiteSpace(customFile) && customFile != "NULL")
                        {
                            try
                            {
                                // Το customFile είναι varbinary, αλλά στο SQL είναι string representation
                                // Προσπαθούμε να το αποθηκεύσουμε
                                File.WriteAllText(filePath, $"[Migrated from TaxSystem - Original binary data]");
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"Error writing custom file for document {newClientId}: {ex.Message}");
                            }
                        }

                        if (DocumentsService.UploadDocument(newClientId, filePath, comments))
                        {
                            count++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error migrating document: {ex.Message}");
                }
            }

            return count;
        }

        private static Dictionary<int, string> LoadObligationDescriptions()
        {
            var descriptions = new Dictionary<int, string>();
            var sqlFile = Path.Combine(TaxFolderPath, "dbo.OBLIGATIONS.Table.sql");
            if (!File.Exists(sqlFile)) return descriptions;

            var content = File.ReadAllText(sqlFile);
            var insertPattern = @"INSERT\s+\[dbo\]\.\[OBLIGATIONS\]\s*\([^)]+\)\s*VALUES\s*\(([^)]+)\)";
            var matches = Regex.Matches(content, insertPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);

            foreach (Match match in matches)
            {
                try
                {
                    var values = ParseInsertValues(match.Groups[1].Value);
                    if (values.Count >= 3)
                    {
                        var id = int.Parse(CleanValue(values[0]));
                        var desc = CleanValue(values[2]);
                        descriptions[id] = desc;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error parsing obligation description: {ex.Message}");
                }
            }

            return descriptions;
        }

        private static string MapObligationToCategory(string obligationDesc)
        {
            if (obligationDesc.Contains("ΦΠΑ") || obligationDesc.Contains("Φ.Π.Α"))
                return "ΦΠΑ";
            if (obligationDesc.Contains("Ε3") || obligationDesc.Contains("Ε-3"))
                return "Ε3";
            if (obligationDesc.Contains("ΦΜΥ") || obligationDesc.Contains("Φ.Μ.Υ"))
                return "ΦΜΥ";
            return "Άλλο";
        }

        private static string BuildClientName(List<string> values)
        {
            // VALUES indices: 0:ID, 1:F_CODE, 2:F_SURNAME_A, 3:F_SURNAME_B, 4:F_NAME, 5:F_FATHERS_SURNAME, 6:F_FATHERS_NAME, 7:F_TITLE
            var name = values.Count > 4 ? CleanValue(values[4]) : ""; // F_NAME at index 4
            var surnameA = values.Count > 2 ? CleanValue(values[2]) : ""; // F_SURNAME_A at index 2
            var surnameB = values.Count > 3 ? CleanValue(values[3]) : ""; // F_SURNAME_B at index 3
            var title = values.Count > 7 ? CleanValue(values[7]) : ""; // F_TITLE at index 7

            if (!string.IsNullOrWhiteSpace(title))
            {
                return $"{title} {name} {surnameA} {surnameB}".Trim();
            }

            return $"{name} {surnameA} {surnameB}".Trim();
        }

        private static string BuildAddress(List<string> values)
        {
            // VALUES indices: F_JOB_ADDRESS is at index 14, F_HOME_ADDRESS is at index 22
            var jobAddress = values.Count > 14 ? CleanValue(values[14]) : "";
            var homeAddress = values.Count > 22 ? CleanValue(values[22]) : "";

            if (!string.IsNullOrWhiteSpace(jobAddress))
                return jobAddress;
            return homeAddress;
        }

        public static List<string> ParseInsertValues(string valuesString)
        {
            var values = new List<string>();
            var current = new System.Text.StringBuilder();
            var inQuotes = false;
            var quoteChar = '\0';
            var parenDepth = 0;

            for (int i = 0; i < valuesString.Length; i++)
            {
                var c = valuesString[i];
                var prevChar = i > 0 ? valuesString[i - 1] : '\0';

                // Handle quoted strings
                if ((c == '\'' || c == '"') && prevChar != '\\')
                {
                    if (!inQuotes)
                    {
                        inQuotes = true;
                        quoteChar = c;
                    }
                    else if (c == quoteChar)
                    {
                        // Check if it's escaped quote (double quote like '')
                        if (i + 1 < valuesString.Length && valuesString[i + 1] == quoteChar)
                        {
                            current.Append(c);
                            i++; // Skip next quote
                            continue;
                        }
                        inQuotes = false;
                        quoteChar = '\0';
                    }
                    current.Append(c);
                }
                // Handle parentheses (for nested functions like CAST(...))
                else if (c == '(' && !inQuotes)
                {
                    parenDepth++;
                    current.Append(c);
                }
                else if (c == ')' && !inQuotes)
                {
                    parenDepth--;
                    current.Append(c);
                }
                // Handle comma separator (only when not in quotes and not in parentheses)
                else if (c == ',' && !inQuotes && parenDepth == 0)
                {
                    values.Add(current.ToString().Trim());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }

            // Add the last value
            if (current.Length > 0)
            {
                values.Add(current.ToString().Trim());
            }

            return values;
        }

        public static string CleanValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "NULL")
                return "";

            value = value.Trim();
            
            // Handle quoted strings (N'...' or '...')
            if (value.StartsWith("N'") && value.EndsWith("'"))
            {
                value = value.Substring(2, value.Length - 3);
            }
            else if (value.StartsWith("'") && value.EndsWith("'"))
            {
                value = value.Substring(1, value.Length - 2);
            }
            // If it's not quoted and not NULL, it might be a number (like F_DOY)
            // Return as-is, but trim whitespace

            return value.Replace("''", "'");
        }

        private static int? ParseNullableInt(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "NULL")
                return null;
            if (int.TryParse(value, out int result))
                return result;
            return null;
        }

        private static DateTime? ParseNullableDateTime(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "NULL")
                return null;

            // Try parsing SQL Server datetime format
            if (value.StartsWith("CAST(N'") && value.Contains("AS DateTime)"))
            {
                var dateStr = value.Substring(7, value.IndexOf("'", 7) - 7);
                if (DateTime.TryParse(dateStr, out DateTime result))
                    return result;
            }
            else if (DateTime.TryParse(value, out DateTime result))
            {
                return result;
            }

            return null;
        }
    }

    public class MigrationResult
    {
        public bool Success { get; set; }
        public int UsersMigrated { get; set; }
        public int ClientsMigrated { get; set; }
        public int ObligationsMigrated { get; set; }
        public int DocumentsMigrated { get; set; }
        public List<string> Messages { get; set; } = new();
        public List<string> Errors { get; set; } = new();
    }

    public static class MigrationCache
    {
        public static Dictionary<int, int> PartyIdMapping { get; set; } = new();
        public static string LastMigrationStats { get; set; } = string.Empty;
        public static List<string> TempValuesStrings { get; set; } = new();
        public static string LastError { get; set; } = string.Empty;
        public static List<string> ErrorList { get; set; } = new();
    }
}

