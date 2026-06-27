using System;
using System.Data.SQLite;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kronos.Models;
using Kronos.Services;
using Xunit;

namespace Kronos.Tests.Integration
{
    /// <summary>
    /// Integration tests του <see cref="BackupService.ExportToZipAsync"/> σε
    /// πραγματική temp SQLite + filesystem. Επικυρώνουν ότι το παραγόμενο ZIP
    /// είναι valid, περιέχει τα αναμενόμενα entries και ότι το <c>metadata.json</c>
    /// deserialize-άρει σωστά με τους seeded πελάτες.
    /// </summary>
    [Collection("Sqlite integration")]
    public sealed class BackupServiceIntegrationTests : IDisposable
    {
        private readonly string _tempRoot;

        public BackupServiceIntegrationTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);

            AppPaths.UseTestRoot(_tempRoot);
            AppPaths.EnsureDirectories();
            DatabaseService.InitializeDatabase();
        }

        public void Dispose()
        {
            try
            {
                SQLiteConnection.ClearAllPools();
                if (Directory.Exists(_tempRoot))
                    Directory.Delete(_tempRoot, recursive: true);
            }
            catch { /* non-fatal */ }
            finally
            {
                AppPaths.ResetToDefault();
            }
        }

        [Fact]
        public async Task ExportToZipAsync_CreatesValidArchive()
        {
            Assert.True(ClientService.CreateClient(new Client
            {
                Name = "BackupTest Co", AFM = "111222333", Email = "b@t.gr"
            }));

            // Προσθέτω δύο dummy documents στο DocumentsDir
            var sampleDocPath = Path.Combine(AppPaths.DocumentsDir, "sample.txt");
            await File.WriteAllTextAsync(sampleDocPath, "hello world");
            var nestedDir = Path.Combine(AppPaths.DocumentsDir, "subfolder");
            Directory.CreateDirectory(nestedDir);
            await File.WriteAllTextAsync(Path.Combine(nestedDir, "nested.txt"), "nested content");

            var zipPath = Path.Combine(_tempRoot, "out.zip");
            var ok = await BackupService.ExportToZipAsync(zipPath);
            Assert.True(ok);
            Assert.True(File.Exists(zipPath));
            Assert.True(new FileInfo(zipPath).Length > 0);

            using var archive = ZipFile.OpenRead(zipPath);
            var names = archive.Entries.Select(e => e.FullName).ToList();

            Assert.Contains("taxsystem.db",              names);
            Assert.Contains("metadata.json",             names);
            Assert.Contains("Documents/sample.txt",      names);
            Assert.Contains("Documents/subfolder/nested.txt", names);
        }

        [Fact]
        public async Task ExportToZipAsync_MetadataJson_ContainsSeededClient()
        {
            Assert.True(ClientService.CreateClient(new Client
            {
                Name = "JSON Inc", AFM = "555666777", Email = "j@son.gr"
            }));

            var zipPath = Path.Combine(_tempRoot, "metadata.zip");
            Assert.True(await BackupService.ExportToZipAsync(zipPath));

            using var archive = ZipFile.OpenRead(zipPath);
            var meta = archive.GetEntry("metadata.json");
            Assert.NotNull(meta);

            using var stream = meta!.Open();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            ms.Position = 0;
            var parsed = JsonSerializer.Deserialize<BackupService.BackupData>(ms.ToArray());
            Assert.NotNull(parsed);
            Assert.Contains(parsed!.Clients, c => c.AFM == "555666777");
        }

        [Fact]
        public async Task ExportToZipAsync_CancellationToken_AbortsGracefully()
        {
            // Προ-σκεδιασμένη ακύρωση: αν δεν λάβει υπ' όψιν το token, ο test
            // θα αποτύχει με timeout/exception διαφορετικού τύπου.
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var zipPath = Path.Combine(_tempRoot, "cancelled.zip");
            var ok = await BackupService.ExportToZipAsync(zipPath, cts.Token);

            Assert.False(ok);
        }

        [Fact]
        public async Task ExportToZipAsync_OverwritesExistingFile()
        {
            var zipPath = Path.Combine(_tempRoot, "overwrite.zip");
            await File.WriteAllTextAsync(zipPath, "dummy content (not a zip)");

            Assert.True(await BackupService.ExportToZipAsync(zipPath));

            // Αν όντως έγινε overwrite, το αρχείο πρέπει να είναι valid zip
            using var archive = ZipFile.OpenRead(zipPath);
            Assert.NotNull(archive.GetEntry("metadata.json"));
        }

        [Fact]
        public void ImportFromJson_InsertsClient_WhenIdNotInDatabase()
        {
            var path = Path.Combine(_tempRoot, "minimal-import.json");
            var json = """
                {
                  "SchemaVersion": 1,
                  "Format": "KronosBackup",
                  "Users": [],
                  "Clients": [
                    { "Id": 99001, "Name": "ImportTest Ltd", "AFM": "112233445", "Email": "i@mp.gr" }
                  ],
                  "Obligations": [],
                  "Documents": [],
                  "BackupDate": "2024-06-01T12:00:00"
                }
                """;
            File.WriteAllText(path, json);

            Assert.True(BackupService.ImportFromJson(path));

            var list = ClientService.GetAllClients();
            Assert.Contains(list, c => c.AFM == "112233445" && c.Name == "ImportTest Ltd");
        }

        [Fact]
        public async Task ImportFromZip_ReplacesDatabaseWithExportedArchive()
        {
            var rootA = Path.Combine(Path.GetTempPath(), "Kronos.Tests.BackupZipA", Guid.NewGuid().ToString("N"));
            var rootB = Path.Combine(Path.GetTempPath(), "Kronos.Tests.BackupZipB", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(rootA);
            Directory.CreateDirectory(rootB);
            try
            {
                AppPaths.UseTestRoot(rootA);
                AppPaths.EnsureDirectories();
                DatabaseService.InitializeDatabase();

                Assert.True(ClientService.CreateClient(new Client
                {
                    Name = "ZipRoundTrip A.E.",
                    AFM = "888999000",
                    Email = "zip@test.gr"
                }));

                var zipPath = Path.Combine(rootA, "roundtrip.zip");
                Assert.True(await BackupService.ExportToZipAsync(zipPath));

                AppPaths.UseTestRoot(rootB);
                AppPaths.EnsureDirectories();
                DatabaseService.InitializeDatabase();
                Assert.DoesNotContain(ClientService.GetAllClients(), c => c.AFM == "888999000");

                Assert.True(BackupService.ImportFromZip(zipPath));
                SQLiteConnection.ClearAllPools();

                var after = ClientService.GetAllClients();
                Assert.Contains(after, c => c.AFM == "888999000" && c.Name == "ZipRoundTrip A.E.");
            }
            finally
            {
                try
                {
                    SQLiteConnection.ClearAllPools();
                }
                catch
                { /* */ }
                AppPaths.ResetToDefault();
                try
                {
                    if (Directory.Exists(rootA)) Directory.Delete(rootA, true);
                }
                catch
                { /* */ }
                try
                {
                    if (Directory.Exists(rootB)) Directory.Delete(rootB, true);
                }
                catch
                { /* */ }
            }
        }
    }
}
