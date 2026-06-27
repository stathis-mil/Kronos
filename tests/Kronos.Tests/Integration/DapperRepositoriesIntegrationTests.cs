using System;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kronos.Models;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Xunit;

namespace Kronos.Tests.Integration
{
    /// <summary>
    /// Integration tests των Dapper repositories (<see cref="ClientReadRepository"/>,
    /// <see cref="ObligationsReadRepository"/>) πάνω σε πραγματική temp SQLite βάση.
    /// </summary>
    [Collection("Sqlite integration")]
    public sealed class DapperRepositoriesIntegrationTests : IDisposable
    {
        private readonly string _tempRoot;

        public DapperRepositoriesIntegrationTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests.Dapper", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);

            AppPaths.UseTestRoot(_tempRoot);
            AppPaths.EnsureDirectories();
            DatabaseService.InitializeDatabase();

            Seed();
        }

        public void Dispose()
        {
            try
            {
                SQLiteConnection.ClearAllPools();
                if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true);
            }
            catch { /* ignore */ }
            finally { AppPaths.ResetToDefault(); }
        }

        private static void Seed()
        {
            var clients = new[]
            {
                new Client { Name = "Alpha AE",     AFM = "111111111", Email = "a@alpha.gr",  Phone = "2101111111" },
                new Client { Name = "Beta OE",      AFM = "222222222", Email = "b@beta.gr",   Phone = "2102222222" },
                new Client { Name = "Γαμα ΙΚΕ",     AFM = "333333333", Email = "g@gamma.gr",  Phone = "6944333333" },
                new Client { Name = "Delta Ltd",    AFM = "444444444", Email = "d@delta.com", Phone = "2104444444" },
            };
            foreach (var c in clients) ClientService.CreateClient(c);

            var allClients = ClientService.GetAllClients();
            var alpha = allClients.First(c => c.Name == "Alpha AE");
            var beta  = allClients.First(c => c.Name == "Beta OE");

            ObligationsService.CreateObligation(new Obligation
            {
                ClientId = alpha.Id, Title = "ΦΠΑ Q1", Category = "ΦΠΑ",
                DueDate = DateTime.Today.AddDays(-10), Status = "pending",
            });
            ObligationsService.CreateObligation(new Obligation
            {
                ClientId = alpha.Id, Title = "ΦΠΑ Q2", Category = "ΦΠΑ",
                DueDate = DateTime.Today.AddDays(3), Status = "pending",
            });
            ObligationsService.CreateObligation(new Obligation
            {
                ClientId = beta.Id, Title = "Ε3", Category = "Εισόδημα",
                DueDate = DateTime.Today.AddDays(15), Status = "pending",
            });
            ObligationsService.CreateObligation(new Obligation
            {
                ClientId = beta.Id, Title = "Παλιά", Category = "ΦΠΑ",
                DueDate = DateTime.Today.AddDays(-100), Status = "completed",
            });
        }

        // --- ClientReadRepository ---

        [Fact]
        public async Task Count_ReturnsAllWhenNoSearch()
        {
            var repo = new ClientReadRepository();
            Assert.Equal(4, await repo.CountAsync());
        }

        [Fact]
        public async Task Count_WithSearchTerm_ReturnsFilteredCount()
        {
            var repo = new ClientReadRepository();
            Assert.Equal(1, await repo.CountAsync("Alpha"));
            Assert.Equal(1, await repo.CountAsync("gamma"));
            // ΑΦΜ 111 πιάνει μόνο το Alpha (111111111)
            Assert.Equal(1, await repo.CountAsync("111111111"));
        }

        [Fact]
        public async Task GetPage_FirstPage_ReturnsOrderedByName()
        {
            var repo = new ClientReadRepository();
            var page = await repo.GetPageAsync(pageIndex: 0, pageSize: 2);
            Assert.Equal(2, page.Count);
            Assert.Equal("Alpha AE", page[0].Name);
            Assert.Equal("Beta OE", page[1].Name);
        }

        [Fact]
        public async Task GetPage_SecondPage_ReturnsRemaining()
        {
            var repo = new ClientReadRepository();
            var page = await repo.GetPageAsync(pageIndex: 1, pageSize: 2);
            Assert.Equal(2, page.Count);
            Assert.Contains(page, p => p.Name == "Delta Ltd");
            Assert.Contains(page, p => p.Name == "Γαμα ΙΚΕ");
        }

        [Fact]
        public async Task GetPage_WithSearch_Filters()
        {
            var repo = new ClientReadRepository();
            var page = await repo.GetPageAsync(0, 10, "beta");
            Assert.Single(page);
            Assert.Equal("Beta OE", page[0].Name);
        }

        [Fact]
        public async Task GetById_ReturnsClient()
        {
            var repo = new ClientReadRepository();
            var alphaId = ClientService.GetAllClients().First(c => c.Name == "Alpha AE").Id;
            var c = await repo.GetByIdAsync(alphaId);
            Assert.NotNull(c);
            Assert.Equal("Alpha AE", c!.Name);
        }

        [Fact]
        public async Task GetById_NotFound_ReturnsNull()
        {
            var repo = new ClientReadRepository();
            var c = await repo.GetByIdAsync(999_999);
            Assert.Null(c);
        }

        [Fact]
        public async Task Search_IsCaseInsensitive()
        {
            var repo = new ClientReadRepository();
            var results = await repo.SearchAsync("ALPHA");
            Assert.Single(results);
            Assert.Equal("Alpha AE", results[0].Name);
        }

        [Fact]
        public async Task Search_MatchesGreek()
        {
            var repo = new ClientReadRepository();
            var results = await repo.SearchAsync("Γαμα");
            Assert.Single(results);
            Assert.Equal("Γαμα ΙΚΕ", results[0].Name);
        }

        [Fact]
        public async Task Search_EmptyTerm_ReturnsAllUpToLimit()
        {
            var repo = new ClientReadRepository();
            var results = await repo.SearchAsync(null, limit: 2);
            Assert.Equal(2, results.Count);
        }

        // --- ObligationsReadRepository ---

        [Fact]
        public async Task GetUpcoming_ReturnsOnlyPendingWithinWindow()
        {
            var repo = new ObligationsReadRepository();
            var results = await repo.GetUpcomingAsync(daysAhead: 7);
            Assert.Single(results);
            Assert.Equal("ΦΠΑ Q2", results[0].Title);
        }

        [Fact]
        public async Task GetUpcoming_LargerWindow_IncludesMore()
        {
            var repo = new ObligationsReadRepository();
            var results = await repo.GetUpcomingAsync(daysAhead: 30);
            // Q2 (+3 days) και Ε3 (+15 days)
            Assert.Equal(2, results.Count);
            Assert.True(results[0].DueDate <= results[1].DueDate, "Should be ordered ascending by DueDate");
        }

        [Fact]
        public async Task GetOverdue_ReturnsOnlyUncompletedOverdue()
        {
            var repo = new ObligationsReadRepository();
            var results = await repo.GetOverdueAsync();
            // ΦΠΑ Q1 (-10 days pending). Η "Παλιά" (-100 days, completed) εξαιρείται.
            Assert.Single(results);
            Assert.Equal("ΦΠΑ Q1", results[0].Title);
        }

        [Fact]
        public async Task GetUpcoming_IncludesJoinedClientName()
        {
            var repo = new ObligationsReadRepository();
            var results = await repo.GetUpcomingAsync(30);
            Assert.All(results, r => Assert.False(string.IsNullOrWhiteSpace(r.ClientName)));
            Assert.Contains(results, r => r.ClientName == "Alpha AE");
        }

        [Fact]
        public async Task CountByStatus_IsCaseInsensitive()
        {
            var repo = new ObligationsReadRepository();
            Assert.Equal(3, await repo.CountByStatusAsync("pending"));
            Assert.Equal(3, await repo.CountByStatusAsync("PENDING"));
            Assert.Equal(1, await repo.CountByStatusAsync("completed"));
            Assert.Equal(0, await repo.CountByStatusAsync("unknown-status"));
        }
    }
}
