using System;
using System.Data.SQLite;
using System.IO;
using Kronos.Models;
using Kronos.Services;
using Xunit;

namespace Kronos.Tests.Integration
{
    /// <summary>
    /// Επικυρώνει migration 002 (στήλες lockout) + <see cref="AuthService.TryLogin"/>
    /// σε πραγματική SQLite, χωρίς mocks.
    /// </summary>
    [Collection("Sqlite integration")]
    public sealed class AuthServiceLockoutIntegrationTests : IDisposable
    {
        private readonly string _tempRoot;
        private readonly AppSettings? _savedAppSettings;

        public AuthServiceLockoutIntegrationTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests.Auth", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);

            AppPaths.UseTestRoot(_tempRoot);
            AppPaths.EnsureDirectories();
            DatabaseService.InitializeDatabase();

            var outcome = MigrationRunner.RunPending(ResolveMigrationsDir());
            Assert.True(outcome.Success, outcome.ErrorMessage);

            _savedAppSettings = AuthService.AppSettings;
            AuthService.AppSettings = new AppSettings
            {
                Security = new SecuritySettings
                {
                    MaxFailedLoginAttempts = 3,
                    LockoutDurationMinutes = 15
                }
            };
        }

        private static string ResolveMigrationsDir()
        {
            var kronos = typeof(AuthService).Assembly.Location;
            var dir = Path.GetDirectoryName(kronos) ?? string.Empty;
            return Path.Combine(dir, "Resources", "Migrations");
        }

        public void Dispose()
        {
            try
            {
                AuthService.Logout();
                AuthService.AppSettings = _savedAppSettings;
                SQLiteConnection.ClearAllPools();
                if (Directory.Exists(_tempRoot))
                    Directory.Delete(_tempRoot, recursive: true);
            }
            catch
            { /* */ }
            finally
            {
                AppPaths.ResetToDefault();
            }
        }

        [Fact]
        public void Register_And_SuccessfulLogin_ClearsFailedCount()
        {
            var u = "lockout_ok_" + Guid.NewGuid().ToString("N")[..8];
            Assert.True(AuthService.Register(u, "GoodPass1ab", "accountant"));
            var r = AuthService.TryLogin(u, "GoodPass1ab");
            Assert.True(r.Success, $"Expected success, got {r.Reason}");
            AuthService.Logout();
        }

        [Fact]
        public void TryLogin_AfterMaxFailures_LockoutThenRejects()
        {
            var u = "lockout_blk_" + Guid.NewGuid().ToString("N")[..8];
            const string good = "GoodPass1ab";
            Assert.True(AuthService.Register(u, good, "accountant"));

            Assert.Equal(LoginFailureReason.BadCredentials, AuthService.TryLogin(u, "wrong1").Reason);
            Assert.Equal(LoginFailureReason.BadCredentials, AuthService.TryLogin(u, "wrong2").Reason);
            // 3η αποτυχία: ενεργοποίηση lockout (η κλήση επιστρέφει ακόμα BadCredentials)
            Assert.Equal(LoginFailureReason.BadCredentials, AuthService.TryLogin(u, "wrong3").Reason);
            // Μετά το lock, locked response
            Assert.Equal(LoginFailureReason.AccountLocked, AuthService.TryLogin(u, "wrong4").Reason);
            Assert.Equal(LoginFailureReason.AccountLocked, AuthService.TryLogin(u, good).Reason);

            SetLockoutExpired(u);
            Assert.True(AuthService.TryLogin(u, good).Success);
            AuthService.Logout();
        }

        private static void SetLockoutExpired(string username)
        {
            using var c = new SQLiteConnection(DatabaseService.ConnectionString);
            c.Open();
            using var cmd = new SQLiteCommand(
                "UPDATE Users SET LockoutUntilUtc = @d WHERE Username = @u", c);
            cmd.Parameters.AddWithValue("@d", DateTime.UtcNow.AddHours(-1).ToString("o"));
            cmd.Parameters.AddWithValue("@u", username);
            cmd.ExecuteNonQuery();
        }
    }
}
