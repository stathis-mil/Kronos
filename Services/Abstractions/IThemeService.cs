namespace Kronos.Services.Abstractions
{
    public interface IThemeService
    {
        /// <summary>Το ενεργό theme.</summary>
        AppTheme CurrentTheme { get; }

        /// <summary>Εφαρμόζει και αποθηκεύει το theme. Δεν πετάει — logs on failure.</summary>
        void SetTheme(AppTheme theme);

        /// <summary>
        /// Καλείται από το App.OnStartup: διαβάζει persisted value (αν υπάρχει)
        /// ή default από appsettings και εφαρμόζει.
        /// </summary>
        void InitializeFromSettings(string defaultThemeFromConfig);
    }

    public enum AppTheme
    {
        Dark,
        Light,
        System
    }
}
