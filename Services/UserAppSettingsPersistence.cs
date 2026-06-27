using System.IO;
using System.Text.Json;

namespace Kronos.Services
{
    /// <summary>
    /// Γράφει partial <c>appsettings.json</c> κάτω από %LocalAppData%\Kronos (ήδη loaded από Host ως user override).
    /// </summary>
    public static class UserAppSettingsPersistence
    {
        public static void SaveSecurityAndBackupAndUi(AppSettings app)
        {
            Directory.CreateDirectory(AppPaths.AppDataRoot);
            var path = Path.Combine(AppPaths.AppDataRoot, "appsettings.json");
            var partial = new
            {
                Security = new
                {
                    app.Security.DefaultAdminUsername,
                    app.Security.ForceAdminPasswordChange,
                    app.Security.MaxFailedLoginAttempts,
                    app.Security.LockoutDurationMinutes,
                    app.Security.SessionIdleLockMinutes
                },
                Backup = new
                {
                    app.Backup.MaxFileSizeMB,
                    app.Backup.AutoBackupOnStartup,
                    app.Backup.ExcludeUserAccountsFromJson
                },
                UI = new
                {
                    app.UI.Theme,
                    app.UI.Language,
                    app.UI.ClientsPageSize
                }
            };
            var json = JsonSerializer.Serialize(partial, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
            AppLog.Info("User app settings written to {Path}", path);
        }
    }
}
