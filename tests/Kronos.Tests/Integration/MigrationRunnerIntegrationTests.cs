using System;
using System.Data.SQLite;
using System.IO;
using Dapper;
using Kronos.Services;
using Xunit;

namespace Kronos.Tests.Integration
{
    [Collection("Sqlite integration")]
    public sealed class MigrationRunnerIntegrationTests : IDisposable
    {
        private readonly string _tempRoot;
        private readonly string _scriptsDir;

        public MigrationRunnerIntegrationTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests.Migrations", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);

            AppPaths.UseTestRoot(_tempRoot);
            AppPaths.EnsureDirectories();
            DatabaseService.InitializeDatabase();

            _scriptsDir = Path.Combine(_tempRoot, "Migrations");
            Directory.CreateDirectory(_scriptsDir);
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

        [Fact]
        public void RunPending_WithNoScripts_Succeeds()
        {
            var outcome = MigrationRunner.RunPending(_scriptsDir);
            Assert.True(outcome.Success, outcome.ErrorMessage);
            Assert.Empty(outcome.ScriptsExecuted);
        }

        [Fact]
        public void RunPending_ExecutesSqlScript_AndRecordsInSchemaVersions()
        {
            File.WriteAllText(Path.Combine(_scriptsDir, "001_CreateTestTable.sql"), @"
                CREATE TABLE IF NOT EXISTS TestMigrationTable (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL
                );
            ");

            var outcome = MigrationRunner.RunPending(_scriptsDir);

            Assert.True(outcome.Success);
            Assert.Single(outcome.ScriptsExecuted);
            Assert.Contains("001_CreateTestTable.sql", outcome.ScriptsExecuted[0]);

            AssertTableExists("TestMigrationTable");
            AssertTableExists("SchemaVersions");
        }

        [Fact]
        public void RunPending_DoesNotReExecuteAppliedScripts()
        {
            File.WriteAllText(Path.Combine(_scriptsDir, "001_Once.sql"),
                "CREATE TABLE IF NOT EXISTS OnceTable (Id INTEGER);");

            var first = MigrationRunner.RunPending(_scriptsDir);
            var second = MigrationRunner.RunPending(_scriptsDir);

            Assert.True(first.Success);
            Assert.True(second.Success);
            Assert.Single(first.ScriptsExecuted);
            Assert.Empty(second.ScriptsExecuted);
        }

        [Fact]
        public void RunPending_RunsMultipleScriptsInOrder()
        {
            File.WriteAllText(Path.Combine(_scriptsDir, "002_Second.sql"),
                "CREATE TABLE IF NOT EXISTS T2 (Id INTEGER);");
            File.WriteAllText(Path.Combine(_scriptsDir, "001_First.sql"),
                "CREATE TABLE IF NOT EXISTS T1 (Id INTEGER);");

            var outcome = MigrationRunner.RunPending(_scriptsDir);

            Assert.True(outcome.Success);
            Assert.Equal(2, outcome.ScriptsExecuted.Length);
            // Αλφαριθμητική σειρά → 001 πριν 002
            Assert.Contains("001_First", outcome.ScriptsExecuted[0]);
            Assert.Contains("002_Second", outcome.ScriptsExecuted[1]);
            AssertTableExists("T1");
            AssertTableExists("T2");
        }

        [Fact]
        public void RunPending_WithBadSql_ReturnsFailure()
        {
            File.WriteAllText(Path.Combine(_scriptsDir, "001_Broken.sql"),
                "THIS IS NOT VALID SQL;");

            var outcome = MigrationRunner.RunPending(_scriptsDir);

            Assert.False(outcome.Success);
            Assert.False(string.IsNullOrEmpty(outcome.ErrorMessage));
        }

        [Fact]
        public void RunPending_MissingDirectory_SucceedsAsNoOp()
        {
            var outcome = MigrationRunner.RunPending(
                Path.Combine(_tempRoot, "does-not-exist"));
            Assert.True(outcome.Success);
            Assert.Empty(outcome.ScriptsExecuted);
        }

        private static void AssertTableExists(string table)
        {
            using var conn = new SQLiteConnection(AppPaths.ConnectionString);
            conn.Open();
            var count = conn.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@n",
                new { n = table });
            Assert.Equal(1, count);
        }
    }
}
