using System.IO;
using Microsoft.Extensions.Configuration;
using Kronos.Services;
using Xunit;

namespace Kronos.Tests
{
    public class AppSettingsTests
    {
        [Fact]
        public void Defaults_AreSafe_WhenNoConfigurationProvided()
        {
            var s = new AppSettings();

            Assert.Equal("Information", s.Logging.MinimumLevel);
            Assert.Equal(14, s.Logging.RetainedFileCountLimit);
            Assert.Equal(10, s.Logging.FileSizeLimitMB);
            Assert.Equal(100, s.Backup.MaxFileSizeMB);
            Assert.False(s.Backup.AutoBackupOnStartup);
            Assert.Equal("admin", s.Security.DefaultAdminUsername);
            Assert.True(s.Security.ForceAdminPasswordChange);
            Assert.Equal("Dark", s.UI.Theme);
            Assert.Equal("el", s.UI.Language);
            Assert.Equal(50, s.UI.ClientsPageSize);
            Assert.False(s.ProductAnalytics.Enabled);
            Assert.Null(s.Update.FeedUrl);
            Assert.Null(s.Update.GithubRepoUrl);
            Assert.Equal(5, s.Security.MaxFailedLoginAttempts);
            Assert.Equal(15, s.Security.LockoutDurationMinutes);
            Assert.Equal(0, s.Security.SessionIdleLockMinutes);
            Assert.False(s.Backup.ExcludeUserAccountsFromJson);
        }

        [Fact]
        public void Bind_ReadsJsonFile_ProducedByRealAppsettings()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "taxsys-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            var path = Path.Combine(tempDir, "appsettings.json");
            File.WriteAllText(path, """
            {
              "Logging": { "MinimumLevel": "Warning", "RetainedFileCountLimit": 5, "FileSizeLimitMB": 50 },
              "Backup":  { "MaxFileSizeMB": 200, "AutoBackupOnStartup": true },
              "Security": { "DefaultAdminUsername": "root", "ForceAdminPasswordChange": false },
              "UI": { "Theme": "Light", "Language": "en" }
            }
            """);

            try
            {
                var config = new ConfigurationBuilder()
                    .SetBasePath(tempDir)
                    .AddJsonFile("appsettings.json")
                    .Build();

                var s = new AppSettings();
                config.Bind(s);

                Assert.Equal("Warning", s.Logging.MinimumLevel);
                Assert.Equal(5, s.Logging.RetainedFileCountLimit);
                Assert.Equal(50, s.Logging.FileSizeLimitMB);
                Assert.Equal(200, s.Backup.MaxFileSizeMB);
                Assert.True(s.Backup.AutoBackupOnStartup);
                Assert.Equal("root", s.Security.DefaultAdminUsername);
                Assert.False(s.Security.ForceAdminPasswordChange);
                Assert.Equal("Light", s.UI.Theme);
                Assert.Equal("en", s.UI.Language);
            }
            finally
            {
                try { Directory.Delete(tempDir, recursive: true); } catch { /* ignore */ }
            }
        }

        [Fact]
        public void RepositoryAppsettings_ParsesWithoutErrors()
        {
            // Το αρχείο υπάρχει δίπλα στο DLL του test project (αντιγράφηκε από την κύρια βάση).
            // Αν λείπει, ο έλεγχος παραλείπεται — τα άλλα tests διασφαλίζουν τη λογική.
            var repoPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (!File.Exists(repoPath))
            {
                return;
            }

            var config = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json")
                .Build();

            var s = new AppSettings();
            config.Bind(s);

            Assert.False(string.IsNullOrWhiteSpace(s.Logging.MinimumLevel));
            Assert.True(s.Logging.RetainedFileCountLimit > 0);
            Assert.True(s.Logging.FileSizeLimitMB > 0);
        }
    }
}
