using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Input;
using Kronos.Services;
using Kronos.Services.Abstractions;

namespace Kronos.ViewModels
{
    public class SettingsViewModel : BaseViewModel
    {
        private readonly IThemeService _themeService;
        private readonly ILocalizationService _localization;
        private readonly AppSettings _app;

        public SettingsViewModel(IThemeService themeService, ILocalizationService localization, AppSettings appSettings)
        {
            _themeService = themeService;
            _localization = localization;
            _app = appSettings;

            var av = typeof(SettingsViewModel).Assembly.GetName().Version;
            AppVersionDisplay = av is null
                ? "Kronos"
                : $"Kronos v{av.Major}.{av.Minor}.{av.Build}";

            Themes = new List<ThemeOption>
            {
                new(AppTheme.Dark,   "🌙 Σκούρο"),
                new(AppTheme.Light,  "☀️ Ανοιχτό"),
                new(AppTheme.System, "🖥️ Σύστημα"),
            };

            _selectedTheme = Themes.Find(t => t.Theme == _themeService.CurrentTheme) ?? Themes[0];

            Languages = new List<LanguageOption>
            {
                new(AppLanguage.El, "🇬🇷 Ελληνικά"),
                new(AppLanguage.En, "🇬🇧 English"),
            };
            _selectedLanguage = Languages.Find(l => l.Language == _localization.CurrentLanguage) ?? Languages[0];

            MaxFailedText = _app.Security.MaxFailedLoginAttempts.ToString(CultureInfo.InvariantCulture);
            LockoutMinText = _app.Security.LockoutDurationMinutes.ToString(CultureInfo.InvariantCulture);
            IdleLockMinText = _app.Security.SessionIdleLockMinutes.ToString(CultureInfo.InvariantCulture);
            _excludeUsersFromJson = _app.Backup.ExcludeUserAccountsFromJson;
            ClientsPageSizeText = _app.UI.ClientsPageSize.ToString(CultureInfo.InvariantCulture);

            SaveSecurityCommand = new RelayCommand(_ => SaveSecurity());
        }

        public List<ThemeOption> Themes { get; }
        public List<LanguageOption> Languages { get; }
        public string AppVersionDisplay { get; }

        public ICommand SaveSecurityCommand { get; }

        private string _maxFailedText = "5";
        public string MaxFailedText
        {
            get => _maxFailedText;
            set => SetProperty(ref _maxFailedText, value);
        }

        private string _lockoutMinText = "15";
        public string LockoutMinText
        {
            get => _lockoutMinText;
            set => SetProperty(ref _lockoutMinText, value);
        }

        private string _idleLockMinText = "0";
        public string IdleLockMinText
        {
            get => _idleLockMinText;
            set => SetProperty(ref _idleLockMinText, value);
        }

        private bool _excludeUsersFromJson;
        public bool ExcludeUsersFromJson
        {
            get => _excludeUsersFromJson;
            set
            {
                if (SetProperty(ref _excludeUsersFromJson, value))
                    _app.Backup.ExcludeUserAccountsFromJson = value;
            }
        }

        private string _clientsPageSizeText = "50";
        public string ClientsPageSizeText
        {
            get => _clientsPageSizeText;
            set => SetProperty(ref _clientsPageSizeText, value);
        }

        private ThemeOption _selectedTheme;
        public ThemeOption SelectedTheme
        {
            get => _selectedTheme;
            set
            {
                if (SetProperty(ref _selectedTheme, value) && value != null)
                {
                    _themeService.SetTheme(value.Theme);
                    _app.UI.Theme = value.Theme.ToString();
                    AppLog.Info("User switched theme to {Theme}", value.Theme);
                }
            }
        }

        private LanguageOption _selectedLanguage;
        public LanguageOption SelectedLanguage
        {
            get => _selectedLanguage;
            set
            {
                if (SetProperty(ref _selectedLanguage, value) && value != null)
                {
                    _localization.SetLanguage(value.Language);
                    _app.UI.Language = value.Language == AppLanguage.El ? "el" : "en";
                    AppLog.Info("User switched language to {Lang}", value.Language);
                }
            }
        }

        private void SaveSecurity()
        {
            try
            {
                if (int.TryParse(MaxFailedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mx))
                    _app.Security.MaxFailedLoginAttempts = Math.Clamp(mx, 0, 100);
                if (int.TryParse(LockoutMinText, out var lo))
                    _app.Security.LockoutDurationMinutes = Math.Clamp(lo, 1, 10_000);
                if (int.TryParse(IdleLockMinText, out var idl))
                    _app.Security.SessionIdleLockMinutes = Math.Clamp(idl, 0, 24 * 60);
                if (int.TryParse(ClientsPageSizeText, out var cps))
                    _app.UI.ClientsPageSize = Math.Clamp(cps, 5, 500);

                _app.Backup.ExcludeUserAccountsFromJson = ExcludeUsersFromJson;
                UserAppSettingsPersistence.SaveSecurityAndBackupAndUi(_app);
                AuditService.Log(
                    AuditService.ActionAppSettings,
                    "AppSettings",
                    null,
                    $"maxFailed={_app.Security.MaxFailedLoginAttempts};lockoutMin={_app.Security.LockoutDurationMinutes};idleLock={_app.Security.SessionIdleLockMinutes};clientPageSize={_app.UI.ClientsPageSize};excludeUsersFromJson={ExcludeUsersFromJson}");
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "SaveSecurity failed");
            }
        }
    }

    public sealed record ThemeOption(AppTheme Theme, string Label);
    public sealed record LanguageOption(AppLanguage Language, string Label);
}
