using System;
using System.Linq;
using System.Windows;
using Kronos.Services.Abstractions;

namespace Kronos.Services
{
    /// <summary>
    /// Αλλάζει το ενεργό theme dictionary στα MergedDictionaries της Application
    /// και ειδοποιεί όποιον ακούει μέσω του <see cref="ThemeChanged"/> event.
    /// </summary>
    public static class ThemeManager
    {
        private const string DarkThemePack  = "pack://application:,,,/Resources/Themes/DarkTheme.xaml";
        private const string LightThemePack = "pack://application:,,,/Resources/Themes/LightTheme.xaml";

        public static AppTheme Current { get; private set; } = AppTheme.Dark;

        public static event EventHandler<AppTheme>? ThemeChanged;

        public static void Apply(AppTheme theme)
        {
            var effective = theme == AppTheme.System ? DetectSystemTheme() : theme;
            var uri = effective == AppTheme.Light ? LightThemePack : DarkThemePack;

            var app = Application.Current;
            if (app == null)
            {
                AppLog.Warn("ThemeManager.Apply called without an Application.Current");
                Current = theme;
                return;
            }

            var existingTheme = app.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source != null && IsThemeDictionary(d.Source.OriginalString));

            var newDict = new ResourceDictionary { Source = new Uri(uri, UriKind.Absolute) };

            if (existingTheme != null)
            {
                var idx = app.Resources.MergedDictionaries.IndexOf(existingTheme);
                app.Resources.MergedDictionaries[idx] = newDict;
            }
            else
            {
                // Εισάγουμε ΠΡΩΤΟ το theme ώστε τα υπόλοιπα styles (Styles.xaml)
                // που κάνουν DynamicResource σε τα brush keys να τα βρίσκουν.
                app.Resources.MergedDictionaries.Insert(0, newDict);
            }

            Current = theme;
            AppLog.Info("Theme applied: requested={Requested} effective={Effective}", theme, effective);
            ThemeChanged?.Invoke(null, theme);
        }

        public static AppTheme Parse(string? name, AppTheme fallback = AppTheme.Dark)
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;
            return name.Trim().ToLowerInvariant() switch
            {
                "dark"   => AppTheme.Dark,
                "light"  => AppTheme.Light,
                "system" => AppTheme.System,
                _ => fallback
            };
        }

        private static bool IsThemeDictionary(string source)
            => source.Contains("/Resources/Themes/", StringComparison.OrdinalIgnoreCase);

        private static AppTheme DetectSystemTheme()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var appsUseLight = key?.GetValue("AppsUseLightTheme");
                if (appsUseLight is int i)
                {
                    return i == 1 ? AppTheme.Light : AppTheme.Dark;
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn("Could not detect system theme: {Error}", ex.Message);
            }
            return AppTheme.Dark;
        }
    }
}
