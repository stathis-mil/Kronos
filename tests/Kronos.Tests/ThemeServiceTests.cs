using System;
using System.IO;
using System.Text.Json;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Xunit;

namespace Kronos.Tests
{
    /// <summary>
    /// Tests για τον <see cref="ThemeManager"/>.Parse και τον
    /// <see cref="ThemeService"/> persistence. Το Apply του ThemeManager απαιτεί
    /// Application.Current οπότε δοκιμάζεται έμμεσα μέσω του service fallback logic
    /// (δεν πετάει, απλά γράφει warning στο log).
    /// </summary>
    [Collection("Sqlite integration")]
    public class ThemeServiceTests : IDisposable
    {
        private readonly string _prefsPath;

        public ThemeServiceTests()
        {
            _prefsPath = Path.Combine(AppPaths.AppDataRoot, "user-preferences.json");
            if (File.Exists(_prefsPath))
            {
                File.Delete(_prefsPath);
            }
        }

        public void Dispose()
        {
            if (File.Exists(_prefsPath))
            {
                File.Delete(_prefsPath);
            }
        }

        [Theory]
        [InlineData("Dark",   AppTheme.Dark)]
        [InlineData("dark",   AppTheme.Dark)]
        [InlineData("DARK",   AppTheme.Dark)]
        [InlineData("Light",  AppTheme.Light)]
        [InlineData("light",  AppTheme.Light)]
        [InlineData("System", AppTheme.System)]
        [InlineData("system", AppTheme.System)]
        public void Parse_ValidNames_ReturnsExpected(string input, AppTheme expected)
        {
            Assert.Equal(expected, ThemeManager.Parse(input));
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("   ")]
        [InlineData("purple-rain")]
        public void Parse_InvalidInput_ReturnsFallback(string? input)
        {
            Assert.Equal(AppTheme.Dark,  ThemeManager.Parse(input, AppTheme.Dark));
            Assert.Equal(AppTheme.Light, ThemeManager.Parse(input, AppTheme.Light));
        }

        [Fact]
        public void InitializeFromSettings_NoPersistedFile_UsesConfigDefault()
        {
            var svc = new ThemeService();
            svc.InitializeFromSettings("Light");
            Assert.Equal(AppTheme.Light, svc.CurrentTheme);
        }

        [Fact]
        public void InitializeFromSettings_InvalidConfigDefault_FallsBackToDark()
        {
            var svc = new ThemeService();
            svc.InitializeFromSettings("neon-banana");
            Assert.Equal(AppTheme.Dark, svc.CurrentTheme);
        }

        [Fact]
        public void SetTheme_PersistsToDisk()
        {
            var svc = new ThemeService();
            svc.InitializeFromSettings("Dark");

            svc.SetTheme(AppTheme.Light);

            Assert.True(File.Exists(_prefsPath), "user-preferences.json should be created");
            var json = File.ReadAllText(_prefsPath);
            Assert.Contains("Light", json);
            Assert.Equal(AppTheme.Light, svc.CurrentTheme);
        }

        [Fact]
        public void InitializeFromSettings_WithPersistedValue_PrefersPersistedOverConfig()
        {
            Directory.CreateDirectory(AppPaths.AppDataRoot);
            File.WriteAllText(_prefsPath, JsonSerializer.Serialize(new { Theme = "System" }));

            var svc = new ThemeService();
            svc.InitializeFromSettings("Light");

            Assert.Equal(AppTheme.System, svc.CurrentTheme);
        }

        [Fact]
        public void InitializeFromSettings_WithCorruptPersistedFile_FallsBackToConfig()
        {
            Directory.CreateDirectory(AppPaths.AppDataRoot);
            File.WriteAllText(_prefsPath, "{not-json");

            var svc = new ThemeService();
            svc.InitializeFromSettings("Light");

            Assert.Equal(AppTheme.Light, svc.CurrentTheme);
        }

        [Fact]
        public void SetTheme_RoundTrip_NewInstanceReadsPersistedValue()
        {
            var svc1 = new ThemeService();
            svc1.InitializeFromSettings("Dark");
            svc1.SetTheme(AppTheme.Light);

            var svc2 = new ThemeService();
            svc2.InitializeFromSettings("Dark"); // config default diaforetiko
            Assert.Equal(AppTheme.Light, svc2.CurrentTheme); // peristed wins
        }
    }
}
