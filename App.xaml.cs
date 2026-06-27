using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.Services.Localization;

namespace Kronos
{
    public partial class App : Application
    {
        private IHost? _host;

        /// <summary>
        /// Global access στο DI container. Χρησιμοποιείται από τα Views code-behind
        /// που δημιουργούνται από XAML και δεν υποστηρίζουν constructor injection.
        /// </summary>
        public static IServiceProvider Services
            => ((App)Current)._host?.Services
                ?? throw new InvalidOperationException("Host has not been initialized yet.");

        public static T GetService<T>() where T : notnull
            => Services.GetRequiredService<T>();

        protected override void OnStartup(StartupEventArgs e)
        {
            // Velopack hook: πρέπει να τρέχει ΠΡΩΤΟ, πριν από WPF init. Ασφαλές
            // ακόμα και σε dev (no-op όταν δεν υπάρχει Velopack infrastructure).
            try
            {
                Velopack.VelopackApp.Build().Run();
            }
            catch (Exception ex)
            {
                // Δεν γράφουμε στο AppLog γιατί δεν έχει αρχικοποιηθεί ακόμα.
                System.Diagnostics.Debug.WriteLine($"VelopackApp.Run failed: {ex.Message}");
            }

            base.OnStartup(e);

            // Hook global exception handlers ΠΡΙΝ οτιδήποτε άλλο, ώστε
            // ακόμα και crash κατά το startup να καταγράφεται.
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            try
            {
                AppPaths.ApplyEnvironmentOverrides();
                AppPaths.EnsureDirectories();

                _host = Host.CreateDefaultBuilder()
                    .ConfigureAppConfiguration((ctx, cfg) =>
                    {
                        cfg.Sources.Clear();
                        cfg.SetBasePath(AppContext.BaseDirectory);
                        // Base config (shipped with app). reloadOnChange ώστε να
                        // διαβάζονται on-the-fly αλλαγές από IOptionsMonitor.
                        cfg.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
                        // User override: %LocalAppData%\Kronos\appsettings.json
                        // Επιτρέπει deployment-wide defaults χωρίς reinstall — οι admins
                        // μπορούν να αλλάζουν SMTP/notifications on the fly.
                        var userOverride = Path.Combine(AppPaths.AppDataRoot, "appsettings.json");
                        cfg.AddJsonFile(userOverride, optional: true, reloadOnChange: true);
                    })
                    .ConfigureServices((ctx, services) =>
                    {
                        services.AddKronosServices(ctx.Configuration);
                    })
                    .Build();

                var settings = _host.Services.GetRequiredService<AppSettings>();
                AppLog.Initialize(settings.Logging);

                // Εκκίνηση hosted services (π.χ. ObligationsNotificationService).
                // Χρησιμοποιούμε fire-and-forget γιατί δεν θέλουμε να μπλοκάρουμε
                // το UI thread· τυχόν exceptions καταγράφονται από τον host.
                _ = _host.StartAsync();

                AppLog.Info("Application starting. Version {Version}, User {User}, Level {Level}",
                    System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "?",
                    Environment.UserName,
                    settings.Logging.MinimumLevel);

                // Εφαρμογή αποθηκευμένου theme (ή fallback σε appsettings.UI.Theme).
                // Το DarkTheme έχει ήδη φορτωθεί στατικά από το App.xaml, οπότε ακόμα
                // κι αν αποτύχει αυτό το βήμα, το UI θα παραμένει λειτουργικό.
                try
                {
                    _host.Services.GetRequiredService<IThemeService>()
                        .InitializeFromSettings(settings.UI.Theme);
                }
                catch (Exception ex)
                {
                    AppLog.Warn("Theme initialization failed: {Error}", ex.Message);
                }

                // Αρχικοποίηση localization (persisted preference → appsettings.UI.Language → EL).
                try
                {
                    var loc = _host.Services.GetRequiredService<ILocalizationService>();
                    loc.InitializeFromSettings(settings.UI.Language);
                    LocalizationHost.Instance.Service = loc;
                }
                catch (Exception ex)
                {
                    AppLog.Warn("Localization initialization failed: {Error}", ex.Message);
                }
            }
            catch (Exception ex)
            {
                // Fallback: αν το hosting στήσιμο αποτύχει, γράφουμε ό,τι μπορούμε
                // σε flat file ώστε να υπάρχει ίχνος.
                TryLogStartupFailure(ex);
            }

            try
            {
                DatabaseService.InitializeDatabase();

                // Εφαρμογή versioned migrations (DbUp). Το outcome δεν διακόπτει
                // το startup αν αποτύχει — η εφαρμογή θα ξεκινήσει με legacy schema
                // και ο χρήστης θα δει error στο audit log.
                var outcome = MigrationRunner.RunPending();
                if (!outcome.Success)
                {
                    MessageBox.Show(
                        $"Εκτελέστηκαν ορισμένα migrations αλλά προέκυψε σφάλμα:\n{outcome.ErrorMessage}",
                        "Προειδοποίηση",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                AppLog.Fatal(ex, "Database initialization failed");
                MessageBox.Show(
                    $"Σφάλμα κατά την προετοιμασία της βάσης δεδομένων:\n{ex.Message}",
                    "Σφάλμα",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            AppLog.Info("Application exiting with code {Code}", e.ApplicationExitCode);
            AppLog.Shutdown();

            try
            {
                if (_host is not null)
                {
                    _host.StopAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
                    _host.Dispose();
                }
            }
            catch
            {
                // Μη ρίξουμε κατά το shutdown.
            }

            base.OnExit(e);
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            AppLog.Error(e.Exception, "Unhandled exception on UI thread");
            MessageBox.Show(
                $"Παρουσιάστηκε απρόσμενο σφάλμα:\n\n{e.Exception.Message}\n\n" +
                "Η εφαρμογή θα προσπαθήσει να συνεχίσει. Αν το πρόβλημα επαναλαμβάνεται, " +
                "ελέγξτε το αρχείο καταγραφής στον φάκελο Logs.",
                "Σφάλμα",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            e.Handled = true;
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            AppLog.Fatal(e.ExceptionObject as Exception,
                "Unhandled exception on AppDomain. IsTerminating={IsTerminating}",
                e.IsTerminating);
        }

        private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            AppLog.Error(e.Exception, "Unobserved task exception");
            e.SetObserved();
        }

        private static void TryLogStartupFailure(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LogsDir);
                var path = Path.Combine(AppPaths.LogsDir, $"startup-{DateTime.Now:yyyyMMdd}.log");
                File.AppendAllText(path,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Startup failure: {ex}{Environment.NewLine}");
            }
            catch
            {
                // ignore — δεν μπορούμε να κάνουμε τίποτα άλλο
            }
        }
    }
}
