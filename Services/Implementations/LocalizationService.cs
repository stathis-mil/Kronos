using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Φορτώνει translation dictionaries από embedded JSON resources
    /// (<c>Resources/Localization/strings.{lang}.json</c>) και υποστηρίζει
    /// runtime switching με <see cref="INotifyPropertyChanged"/>.
    ///
    /// Οι XAML bindings παρακολουθούν το <c>Item[]</c> property (WPF convention
    /// για indexer bindings) και ξαναυπολογίζονται όταν κληθεί <see cref="SetLanguage"/>.
    /// </summary>
    public sealed class LocalizationService : ILocalizationService
    {
        private sealed class UserPrefs { public string? Language { get; set; } public string? Theme { get; set; } }

        private readonly string _prefsPath;
        private readonly Dictionary<AppLanguage, IReadOnlyDictionary<string, string>> _cache = new();

        public event PropertyChangedEventHandler? PropertyChanged;
        public AppLanguage CurrentLanguage { get; private set; } = AppLanguage.El;

        public IReadOnlyList<AppLanguage> SupportedLanguages { get; } =
            new[] { AppLanguage.El, AppLanguage.En };

        public string this[string key] => Get(key);

        public LocalizationService()
        {
            _prefsPath = Path.Combine(AppPaths.AppDataRoot, "user-preferences.json");
            LoadDictionary(AppLanguage.El);
            LoadDictionary(AppLanguage.En);
        }

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (_cache.TryGetValue(CurrentLanguage, out var dict) && dict.TryGetValue(key, out var value))
                return value;

            // Fallback: EL dictionary
            if (CurrentLanguage != AppLanguage.El
                && _cache.TryGetValue(AppLanguage.El, out var fallback)
                && fallback.TryGetValue(key, out var fv))
                return fv;

            // Ultimate fallback: επιστρέφουμε το key σε square brackets ώστε να
            // φαίνεται άμεσα τι λείπει στο UI κατά το development.
            return $"[{key}]";
        }

        public string Format(string key, params object?[] args)
        {
            var template = Get(key);
            try { return string.Format(template, args); }
            catch (FormatException) { return template; }
        }

        public void SetLanguage(AppLanguage language)
        {
            if (language == CurrentLanguage) return;
            CurrentLanguage = language;
            PersistPreference(language);
            RaiseAllChanged();
        }

        public void InitializeFromSettings(string defaultLanguageFromConfig)
        {
            var lang = ReadPersistedLanguage()
                       ?? Parse(defaultLanguageFromConfig)
                       ?? AppLanguage.El;
            CurrentLanguage = lang;
            RaiseAllChanged();
        }

        // --- Private helpers ---

        private void LoadDictionary(AppLanguage lang)
        {
            var fileName = $"strings.{lang.ToString().ToLowerInvariant()}.json";
            try
            {
                // 1ος τόπος: δίπλα στο assembly (Content file από το project output).
                var asmLocation = Assembly.GetExecutingAssembly().Location;
                var baseDir = string.IsNullOrEmpty(asmLocation)
                    ? AppContext.BaseDirectory
                    : Path.GetDirectoryName(asmLocation) ?? AppContext.BaseDirectory;

                var candidate = Path.Combine(baseDir, "Resources", "Localization", fileName);

                // 2ος τόπος: BaseDirectory (όταν τρέχουμε από test runner σε διαφορετικό CWD).
                if (!File.Exists(candidate))
                {
                    candidate = Path.Combine(AppContext.BaseDirectory, "Resources", "Localization", fileName);
                }

                // 3ος τόπος: source tree (χρήσιμο για unit tests που τρέχουν από temp dirs).
                if (!File.Exists(candidate))
                {
                    var upwards = FindSourceResourceFile(fileName);
                    if (upwards is not null) candidate = upwards;
                }

                if (!File.Exists(candidate))
                {
                    AppLog.Warn("Localization: resource file not found ({File})", fileName);
                    _cache[lang] = new Dictionary<string, string>();
                    return;
                }

                using var stream = File.OpenRead(candidate);
                var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(stream,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                _cache[lang] = dict ?? new Dictionary<string, string>();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Localization: failed to load {Lang}", lang);
                _cache[lang] = new Dictionary<string, string>();
            }
        }

        /// <summary>Αναζήτηση προς τα πάνω στο filesystem για το source resource (dev/test scenario).</summary>
        private static string? FindSourceResourceFile(string fileName)
        {
            try
            {
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                for (int i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
                {
                    var test = Path.Combine(dir.FullName, "Resources", "Localization", fileName);
                    if (File.Exists(test)) return test;
                }
            }
            catch { /* best effort */ }
            return null;
        }

        private AppLanguage? ReadPersistedLanguage()
        {
            try
            {
                if (!File.Exists(_prefsPath)) return null;
                var json = File.ReadAllText(_prefsPath);
                var prefs = JsonSerializer.Deserialize<UserPrefs>(json);
                return Parse(prefs?.Language);
            }
            catch { return null; }
        }

        private void PersistPreference(AppLanguage lang)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.AppDataRoot);

                UserPrefs prefs;
                if (File.Exists(_prefsPath))
                {
                    try
                    {
                        var existing = File.ReadAllText(_prefsPath);
                        prefs = JsonSerializer.Deserialize<UserPrefs>(existing) ?? new UserPrefs();
                    }
                    catch { prefs = new UserPrefs(); }
                }
                else prefs = new UserPrefs();

                prefs.Language = lang.ToString().ToLowerInvariant();
                File.WriteAllText(_prefsPath,
                    JsonSerializer.Serialize(prefs, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                AppLog.Warn("Localization: failed to persist preference: {Error}", ex.Message);
            }
        }

        private static AppLanguage? Parse(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            return s.Trim().ToLowerInvariant() switch
            {
                "el" or "gr" or "ελληνικά" => AppLanguage.El,
                "en" or "english"          => AppLanguage.En,
                _ => null,
            };
        }

        private void RaiseAllChanged()
        {
            OnPropertyChanged(nameof(CurrentLanguage));
            // Με empty string, όλα τα bindings (συμπ. indexer) ξαναϋπολογίζονται.
            OnPropertyChanged(string.Empty);
            OnPropertyChanged("Item[]");
        }

        private void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
