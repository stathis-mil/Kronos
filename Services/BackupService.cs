using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kronos.Models;

namespace Kronos.Services
{
    public class BackupService
    {
        private static string BackupsPath => AppPaths.BackupsDir;

        public class BackupData
        {
            /// <summary>Schema versioning για forward-compatible import.</summary>
            public int SchemaVersion { get; set; } = 1;

            public string Format { get; set; } = "KronosBackup";

            public List<User> Users { get; set; } = new();
            public List<Client> Clients { get; set; } = new();
            public List<Obligation> Obligations { get; set; } = new();
            public List<DocumentInfo> Documents { get; set; } = new();
            public DateTime BackupDate { get; set; } = DateTime.Now;
        }

        public class DocumentInfo
        {
            public int Id { get; set; }
            public int ClientId { get; set; }
            public string FileName { get; set; } = string.Empty;
            public string? Description { get; set; }
            public DateTime UploadDate { get; set; }
        }

        public static bool ExportToJson(string? filePath = null)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath))
                {
                    var fileName = $"backup_{DateTime.Now:yyyyMMdd_HHmmss}.json";
                    filePath = Path.Combine(BackupsPath, fileName);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                var backupData = BuildBackupData();
                var json = JsonSerializer.Serialize(backupData, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(filePath, json);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "ExportToJson failed");
                return false;
            }
        }

        public static bool ExportToZip(string? filePath = null)
        {
            // Sync-over-async wrapper για backward compatibility με το υπάρχον UI code.
            // Το async path είναι η προτιμώμενη διαδρομή — βλ. ExportToZipAsync.
            try
            {
                return ExportToZipAsync(filePath).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "ExportToZip failed");
                return false;
            }
        }

        /// <summary>
        /// Κανονικά async export σε ZIP: τα αρχεία (Documents + database + metadata.json)
        /// γράφονται απευθείας ως zip entries μέσω <see cref="Stream.CopyToAsync(Stream, CancellationToken)"/>,
        /// χωρίς ενδιάμεσο temp directory. Ιδανικό για μεγάλους φακέλους Documents.
        /// </summary>
        public static async Task<bool> ExportToZipAsync(string? filePath = null, CancellationToken ct = default)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath))
                {
                    var fileName = $"backup_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
                    filePath = Path.Combine(BackupsPath, fileName);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                if (File.Exists(filePath)) File.Delete(filePath);

                // FileStream με async flag ενεργοποιεί το true async I/O (IOCP) στα Windows.
                await using var zipStream = new FileStream(
                    filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    bufferSize: 81920, useAsync: true);

                using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: false))
                {
                    // 1) Database file (copy-based ώστε να αποφύγουμε locking)
                    if (File.Exists(AppPaths.DbPath))
                    {
                        await AddFileEntryAsync(archive, AppPaths.DbPath, "taxsystem.db", ct).ConfigureAwait(false);
                    }

                    // 2) Metadata JSON — serialized στο RAM, γράφεται στο entry stream
                    await AddJsonMetadataEntryAsync(archive, "metadata.json", ct).ConfigureAwait(false);

                    // 3) Documents folder (αναδρομικά)
                    var docsSource = AppPaths.DocumentsDir;
                    if (Directory.Exists(docsSource))
                    {
                        foreach (var file in Directory.EnumerateFiles(docsSource, "*", SearchOption.AllDirectories))
                        {
                            ct.ThrowIfCancellationRequested();
                            var relative = Path.GetRelativePath(docsSource, file);
                            var entryName = Path.Combine("Documents", relative).Replace('\\', '/');
                            await AddFileEntryAsync(archive, file, entryName, ct).ConfigureAwait(false);
                        }
                    }
                }

                AppLog.Info("ZIP backup exported to {Path}", filePath);
                return true;
            }
            catch (OperationCanceledException)
            {
                AppLog.Warn("ZIP backup cancelled by user");
                return false;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "ExportToZipAsync failed");
                return false;
            }
        }

        private static async Task AddFileEntryAsync(ZipArchive archive, string sourcePath, string entryName, CancellationToken ct)
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            entry.LastWriteTime = File.GetLastWriteTime(sourcePath);

            await using var entryStream = entry.Open();
            await using var source = new FileStream(
                sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 81920, useAsync: true);
            await source.CopyToAsync(entryStream, 81920, ct).ConfigureAwait(false);
        }

        private static async Task AddJsonMetadataEntryAsync(ZipArchive archive, string entryName, CancellationToken ct)
        {
            var backupData = BuildBackupData();
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            await using var entryStream = entry.Open();
            await JsonSerializer.SerializeAsync(entryStream, backupData,
                new JsonSerializerOptions { WriteIndented = true }, ct).ConfigureAwait(false);
        }

        private static BackupData BuildBackupData()
        {
            var backupData = new BackupData
            {
                SchemaVersion = 1,
                Format = "KronosBackup"
            };

            var excludeUsers = AuthService.AppSettings?.Backup.ExcludeUserAccountsFromJson == true;
            if (!excludeUsers)
            {
                using (var connection = new SQLiteConnection(DatabaseService.ConnectionString))
                {
                    connection.Open();
                    var query = "SELECT Id, Username, PasswordHash, Role, CreatedAt FROM Users";
                    using var command = new SQLiteCommand(query, connection);
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        backupData.Users.Add(new User
                        {
                            Id = reader.GetInt32(0),
                            Username = reader.GetString(1),
                            PasswordHash = reader.GetString(2),
                            Role = reader.GetString(3),
                            CreatedAt = reader.GetDateTime(4)
                        });
                    }
                }
            }

            backupData.Clients = ClientService.GetAllClients();
            backupData.Obligations = ObligationsService.GetAllObligations();

            foreach (var doc in DocumentsService.GetAllDocuments())
            {
                backupData.Documents.Add(new DocumentInfo
                {
                    Id = doc.Id,
                    ClientId = doc.ClientId,
                    FileName = doc.FileName,
                    Description = doc.Description,
                    UploadDate = doc.UploadDate
                });
            }

            return backupData;
        }

        public static bool ImportFromJson(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return false;
                }

                var json = File.ReadAllText(filePath);
                var backupData = JsonSerializer.Deserialize<BackupData>(json);

                if (backupData == null)
                {
                    return false;
                }

                // Import Users (skip if username exists)
                foreach (var user in backupData.Users)
                {
                    using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                    connection.Open();
                    var checkQuery = "SELECT COUNT(*) FROM Users WHERE Username = @username";
                    using (var checkCommand = new SQLiteCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@username", user.Username);
                        var count = Convert.ToInt32(checkCommand.ExecuteScalar());
                        if (count == 0)
                        {
                            var insertQuery = "INSERT INTO Users (Username, PasswordHash, Role) VALUES (@username, @passwordHash, @role)";
                            using var insertCommand = new SQLiteCommand(insertQuery, connection);
                            insertCommand.Parameters.AddWithValue("@username", user.Username);
                            insertCommand.Parameters.AddWithValue("@passwordHash", user.PasswordHash);
                            insertCommand.Parameters.AddWithValue("@role", user.Role);
                            insertCommand.ExecuteNonQuery();
                        }
                    }
                }

                // Import Clients
                foreach (var client in backupData.Clients)
                {
                    var existing = ClientService.GetClientById(client.Id);
                    if (existing == null)
                    {
                        ClientService.CreateClient(client);
                    }
                }

                // Import Obligations
                foreach (var obligation in backupData.Obligations)
                {
                    ObligationsService.CreateObligation(obligation);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Ανάκτηση πλήρους ZIP backup: αντικαθιστά το <c>taxsystem.db</c> και τον φάκελο Documents.
        /// Μετά την επιτυχή εισαγωγή συνιστάται **επανεκκίνηση** της εφαρμογής (ώστε όλα τα in-memory state να ξαναδιαβάσουν τη βάση).
        /// </summary>
        public static bool ImportFromZip(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                    return false;

                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);

                var dbEntry = archive.GetEntry("taxsystem.db");
                if (dbEntry is null)
                {
                    AppLog.Warn("ImportFromZip: missing taxsystem.db in {Path}", filePath);
                    return false;
                }

                try
                {
                    System.Data.SQLite.SQLiteConnection.ClearAllPools();
                }
                catch
                { /* */ }

                var dbp = AppPaths.DbPath;
                void TryDelete(string? p)
                {
                    if (string.IsNullOrEmpty(p) || !File.Exists(p)) return;
                    try
                    {
                        File.Delete(p);
                    }
                    catch
                    { /* */ }
                }

                TryDelete(dbp);
                TryDelete(dbp + "-wal");
                TryDelete(dbp + "-shm");
                TryDelete(dbp + "-journal");

                var dataDir = Path.GetDirectoryName(dbp);
                if (string.IsNullOrEmpty(dataDir)) return false;
                Directory.CreateDirectory(dataDir);

                var temp = Path.Combine(Path.GetTempPath(), "kronos-restore-" + Guid.NewGuid().ToString("N") + ".db");
                using (var es = dbEntry.Open())
                using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    es.CopyTo(fs);
                }

                File.Move(temp, dbp, overwrite: true);

                if (Directory.Exists(AppPaths.DocumentsDir))
                {
                    try
                    {
                        Directory.Delete(AppPaths.DocumentsDir, true);
                    }
                    catch (Exception ex)
                    {
                        AppLog.Error(ex, "ImportFromZip: could not fully clear DocumentsDir");
                    }
                }

                Directory.CreateDirectory(AppPaths.DocumentsDir);

                const string docPrefix = "Documents/";
                foreach (var e in archive.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name) || e.FullName.EndsWith('/'))
                        continue;
                    var full = e.FullName.Replace('\\', '/');
                    if (!full.StartsWith(docPrefix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var rel = full.Substring(docPrefix.Length);
                    if (string.IsNullOrEmpty(rel)) continue;
                    var dest = Path.Combine(AppPaths.DocumentsDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    var ddir = Path.GetDirectoryName(dest);
                    if (!string.IsNullOrEmpty(ddir))
                        Directory.CreateDirectory(ddir);
                    using (var es = e.Open())
                    using (var fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        es.CopyTo(fs);
                    }
                }

                AuditService.Log(AuditService.ActionUpdate, "Backup", null, $"import_zip={Path.GetFileName(filePath)}");
                AppLog.Info("ImportFromZip completed from {Path}", filePath);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "ImportFromZip failed");
                return false;
            }
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }
            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                var destSubDir = Path.Combine(destDir, Path.GetFileName(dir));
                CopyDirectory(dir, destSubDir);
            }
        }
    }
}

