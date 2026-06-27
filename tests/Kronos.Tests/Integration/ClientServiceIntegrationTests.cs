using System;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using Kronos.Models;
using Kronos.Services;
using Xunit;

namespace Kronos.Tests.Integration
{
    /// <summary>
    /// Integration tests του <see cref="ClientService"/> πάνω σε πραγματική
    /// temporary SQLite βάση. Επικυρώνουν ότι:
    ///   • οι νέες SQL-level queries (LIKE/ESCAPE/COLLATE NOCASE) δουλεύουν σωστά,
    ///   • η pagination (LIMIT/OFFSET) επιστρέφει το σωστό slice,
    ///   • τα indexes δημιουργούνται κατά την αρχικοποίηση.
    /// </summary>
    [Collection("Sqlite integration")]
    public sealed class ClientServiceIntegrationTests : IDisposable
    {
        private readonly string _tempRoot;

        public ClientServiceIntegrationTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);

            AppPaths.UseTestRoot(_tempRoot);
            AppPaths.EnsureDirectories();
            DatabaseService.InitializeDatabase();

            SeedClients();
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

        private static void SeedClients()
        {
            var seeds = new[]
            {
                new Client { Name = "Παπαδόπουλος Α.Ε.", AFM = "123456789", Email = "info@papa.gr",    Phone = "2101234567", DOY = "Α΄ Αθηνών" },
                new Client { Name = "Smith Ltd",         AFM = "987654321", Email = "hello@smith.com", Phone = "2109999999", DOY = "Β΄ Αθηνών" },
                new Client { Name = "Δημητρίου Ιωάννης", AFM = "555111222", Email = "dim@mail.gr",     Phone = "6944000000", Cellphone = "6988111222" },
                new Client { Name = "ALPHA Solutions",   AFM = "111222333", Email = "x@alpha.gr",      Phone = "2103334444" },
                new Client { Name = "Beta OE",           AFM = "444555666", Email = "b@beta.gr" },
                new Client { Name = "Γαμα ΙΚΕ",          AFM = "777888999", Email = "g@gamma.gr" },
            };
            foreach (var c in seeds)
                Assert.True(ClientService.CreateClient(c), $"Seed failed for {c.Name}");
        }

        // ---- SearchClients ----

        [Fact]
        public void SearchClients_EmptyTerm_ReturnsAll()
        {
            var all = ClientService.SearchClients(null);
            Assert.Equal(6, all.Count);
        }

        [Fact]
        public void SearchClients_ByName_CaseInsensitive()
        {
            var results = ClientService.SearchClients("smith");
            Assert.Single(results);
            Assert.Equal("Smith Ltd", results[0].Name);
        }

        [Fact]
        public void SearchClients_ByGreekName_MatchesCorrectly()
        {
            var results = ClientService.SearchClients("Παπα");
            Assert.Single(results);
            Assert.StartsWith("Παπαδόπουλος", results[0].Name);
        }

        [Fact]
        public void SearchClients_ByAfm_ExactAndPartial()
        {
            Assert.Single(ClientService.SearchClients("123456789"));
            Assert.Equal(2, ClientService.SearchClients("555").Count); // 555111222 + 444555666
        }

        [Fact]
        public void SearchClients_ByEmailDomain_WorksCrossField()
        {
            var results = ClientService.SearchClients("@mail.gr");
            Assert.Single(results);
            Assert.Equal("Δημητρίου Ιωάννης", results[0].Name);
        }

        [Fact]
        public void SearchClients_WithLikeWildcard_IsTreatedAsLiteral()
        {
            // Ο χρήστης πληκτρολογεί '%' → πρέπει να γίνει escape και να μην
            // ταιριάζει τα πάντα. Κανένας seed client δεν έχει literal '%' → 0 rows.
            var results = ClientService.SearchClients("%");
            Assert.Empty(results);
        }

        [Fact]
        public void SearchClients_WithUnderscore_IsTreatedAsLiteral()
        {
            var results = ClientService.SearchClients("_");
            Assert.Empty(results);
        }

        [Fact]
        public void SearchClients_RespectsLimit()
        {
            var results = ClientService.SearchClients(null, limit: 2);
            Assert.Equal(2, results.Count);
        }

        [Fact]
        public void SearchClients_Ordering_ByNameCaseInsensitive()
        {
            var all = ClientService.SearchClients(null);
            var names = all.Select(c => c.Name).ToList();
            // COLLATE NOCASE → ταξινόμηση case-insensitive (ASCII). Τα ελληνικά
            // χρησιμοποιούν Unicode collation της βάσης — διασφαλίζουμε ότι
            // τα ASCII-based entries ταξινομούνται πριν από τα ελληνικά.
            var alphaIdx = names.IndexOf("ALPHA Solutions");
            var betaIdx  = names.IndexOf("Beta OE");
            var smithIdx = names.IndexOf("Smith Ltd");
            Assert.True(alphaIdx < betaIdx,  $"ALPHA should precede Beta (got {alphaIdx} vs {betaIdx})");
            Assert.True(betaIdx  < smithIdx, $"Beta should precede Smith (got {betaIdx} vs {smithIdx})");
        }

        // ---- GetClientsPage ----

        [Fact]
        public void GetClientsPage_FirstPage_ReturnsExpectedSize()
        {
            var (items, total) = ClientService.GetClientsPage(0, 2);
            Assert.Equal(2, items.Count);
            Assert.Equal(6, total);
        }

        [Fact]
        public void GetClientsPage_SecondPage_SkipsFirstBatch()
        {
            var (page1, _) = ClientService.GetClientsPage(0, 2);
            var (page2, _) = ClientService.GetClientsPage(1, 2);
            Assert.NotEqual(page1[0].Id, page2[0].Id);
            Assert.NotEqual(page1[1].Id, page2[0].Id);
        }

        [Fact]
        public void GetClientsPage_BeyondLastPage_ReturnsEmpty()
        {
            var (items, total) = ClientService.GetClientsPage(10, 2);
            Assert.Empty(items);
            Assert.Equal(6, total);
        }

        [Fact]
        public void GetClientsPage_WithSearch_CountReflectsFilter()
        {
            var (items, total) = ClientService.GetClientsPage(0, 10, "mail.gr");
            Assert.Single(items);
            Assert.Equal(1, total);
        }

        [Fact]
        public void GetClientsPage_NormalizesInvalidArgs()
        {
            // pageIndex < 0 → 0,  pageSize > limit → clamp,  pageSize < 1 → 1
            var (items, _) = ClientService.GetClientsPage(-5, 2);
            Assert.Equal(2, items.Count);

            var (page, _) = ClientService.GetClientsPage(0, 99_999);
            Assert.Equal(6, page.Count); // όλα τα seeds
        }

        // ---- Indexes ----

        [Fact]
        public void Indexes_AreCreatedOnInitialization()
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();
            using var cmd = new SQLiteCommand(
                "SELECT name FROM sqlite_master WHERE type='index' AND name LIKE 'idx_%'",
                connection);
            using var reader = cmd.ExecuteReader();

            var idxs = new System.Collections.Generic.List<string>();
            while (reader.Read()) idxs.Add(reader.GetString(0));

            Assert.Contains("idx_clients_name", idxs);
            Assert.Contains("idx_clients_afm",  idxs);
            Assert.Contains("idx_obligations_clientid", idxs);
            Assert.Contains("idx_obligations_duedate",  idxs);
            Assert.Contains("idx_obligations_status",   idxs);
            Assert.Contains("idx_documents_clientid",   idxs);
        }
    }
}
