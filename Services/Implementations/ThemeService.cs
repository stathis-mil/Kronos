using System;
using System.IO;
using System.Text.Json;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Διαχειρίζεται το επιλεγμένο theme και το persist-άρει σε αρχείο
    /// <c>user-preferences.json</c> μέσα στο LocalAppData (ξεχωριστό από το
    /// bundled appsettings.json που είναι read-only).
    /// </summary>
    public sealed class ThemeService : IThemeService
    {
        private sealed class UserPreferences
        {
            public string? Theme { get; set; }
        }

        private readonly string _prefsPath;

        public AppTheme CurrentTheme { get; private set; } = AppTheme.Dark;

        public ThemeService()
        {
            _prefsPath = Path.Combine(AppPaths.AppDataRoot, "user-preferences.json");
        }

        public void InitializeFromSettings(string defaultThemeFromConfig)
        {
            var persisted = ReadPersistedTheme();
            var effective = persisted ?? ThemeManager.Parse(defaultThemeFromConfig, AppTheme.Dark);

            CurrentTheme = effective;
            try
            {
                ThemeManager.Apply(effective);
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Failed to apply initial theme {Theme}", effective);
            }
        }

        public void SetTheme(AppTheme theme)
        {
            CurrentTheme = theme;
            try
            {
                ThemeManager.Apply(theme);
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Failed to apply theme {Theme}", theme);
            }

            try
            {
                Directory.CreateDirectory(AppPaths.AppDataRoot);
                var prefs = new UserPreferences { Theme = theme.ToString() };
                File.WriteAllText(_prefsPath,
                    JsonSerializer.Serialize(prefs, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                AppLog.Warn("Could not persist theme preference: {Error}", ex.Message);
            }
        }

        private AppTheme? ReadPersistedTheme()
        {
            try
            {
                if (!File.Exists(_prefsPath)) return null;
                var json = File.ReadAllText(_prefsPath);
                var prefs = JsonSerializer.Deserialize<UserPreferences>(json);
                if (prefs == null || string.IsNullOrWhiteSpace(prefs.Theme)) return null;
                return ThemeManager.Parse(prefs.Theme, AppTheme.Dark);
            }
            catch (Exception ex)
            {
                AppLog.Warn("Could not read user preferences: {Error}", ex.Message);
                return null;
            }
        }
    }
}
