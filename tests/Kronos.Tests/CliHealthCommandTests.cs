using System;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kronos.Cli;
using Xunit;

namespace Kronos.Tests
{
    /// <summary>
    /// Tests για το cross-platform health endpoint του CLI.
    /// Ελέγχουμε τόσο το one-shot report (<see cref="HealthCommand.BuildReport"/>),
    /// όσο και live HTTP server μέσω loopback.
    /// </summary>
    public sealed class CliHealthCommandTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly string _dbPath;

        public CliHealthCommandTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests.CliHealth", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);

            _dbPath = Path.Combine(_tempDir, "taxsystem.db");
        }

        public void Dispose()
        {
            try
            {
                SQLiteConnection.ClearAllPools();
                if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
            }
            catch { /* ignore */ }
        }

        [Fact]
        public void BuildReport_MissingDataDir_ReportsUnhealthy()
        {
            var report = HealthCommand.BuildReport(Path.Combine(_tempDir, "nope"));
            Assert.Equal("unhealthy", report.Status);
            Assert.Contains(report.Checks, c => c.Name == "data_dir" && c.Status == "fail");
        }

        [Fact]
        public void BuildReport_MissingDb_ReportsUnhealthy()
        {
            var report = HealthCommand.BuildReport(_tempDir);
            Assert.Equal("unhealthy", report.Status);
            Assert.Contains(report.Checks, c => c.Name == "database" && c.Status == "fail");
        }

        [Fact]
        public void BuildReport_ValidDb_ReportsHealthy()
        {
            CreateMinimalDb(_dbPath);
            var report = HealthCommand.BuildReport(_tempDir);

            Assert.Equal("healthy", report.Status);
            Assert.All(report.Checks, c => Assert.NotEqual("fail", c.Status));
            Assert.Contains(report.Checks, c => c.Name == "database" && c.Message.Contains("clients="));
        }

        [Fact]
        public async Task HealthzServer_ReturnsHealthyWhenDbValid()
        {
            CreateMinimalDb(_dbPath);

            int port = GetFreePort();
            var args = new System.Collections.Generic.Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase)
            {
                ["data-dir"] = _tempDir,
                ["port"] = port.ToString(),
            };

            var serverTask = Task.Run(() => HealthCommand.RunServer(args));
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                // Περιμένουμε λίγο να ανεβεί ο listener.
                await WaitForHealthz(client, port);

                var resp = await client.GetAsync($"http://localhost:{port}/healthz");
                var body = await resp.Content.ReadAsStringAsync();

                Assert.Equal(200, (int)resp.StatusCode);
                Assert.Contains("healthy", body);
            }
            finally
            {
                // Απλό cleanup — στέλνουμε Ctrl+C handler δεν μας δίνει programmatic
                // cancel. Αφήνουμε τον listener να terminateριστεί με το test process.
                await Task.Delay(100);
            }
        }

        private static async Task WaitForHealthz(HttpClient client, int port)
        {
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    var r = await client.GetAsync($"http://localhost:{port}/healthz");
                    if ((int)r.StatusCode == 200 || (int)r.StatusCode == 503) return;
                }
                catch { /* not ready yet */ }
                await Task.Delay(100);
            }
            throw new TimeoutException("Healthz server never came up");
        }

        private static int GetFreePort()
        {
            var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            l.Start();
            var port = ((System.Net.IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        private static void CreateMinimalDb(string path)
        {
            SQLiteConnection.CreateFile(path);
            using var conn = new SQLiteConnection($"Data Source={path};Version=3;");
            conn.Open();
            using var cmd = new SQLiteCommand(
                @"CREATE TABLE Clients (Id INTEGER PRIMARY KEY, Name TEXT);
                  INSERT INTO Clients(Name) VALUES ('A'), ('B');", conn);
            cmd.ExecuteNonQuery();
        }
    }
}
