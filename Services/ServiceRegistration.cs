using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Kronos.ViewModels;

namespace Kronos.Services
{
    /// <summary>
    /// Κεντρική εγγραφή services και ViewModels στο DI container.
    /// Καλείται από το <see cref="App.ConfigureServices"/>.
    /// </summary>
    public static class ServiceRegistration
    {
        public static IServiceCollection AddKronosServices(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            // Configuration — bind & register as singleton + individual section options.
            var appSettings = new AppSettings();
            configuration.Bind(appSettings);
            services.AddSingleton(appSettings);
            AuthService.AppSettings = appSettings;
            services.AddSingleton(appSettings.Logging);
            services.AddSingleton(appSettings.Backup);
            services.AddSingleton(appSettings.Security);
            services.AddSingleton(appSettings.UI);
            services.AddSingleton(appSettings.Email);
            services.AddSingleton(appSettings.Notifications);
            services.AddSingleton(appSettings.Update);

            // IOptionsMonitor<T> — επιτρέπει live reload για services που διαβάζουν
            // ρυθμίσεις κατά τη διάρκεια ζωής της εφαρμογής (π.χ. SMTP, Notifications).
            // Οι αλλαγές στο appsettings.json γίνονται pick-up χωρίς restart.
            services.AddOptions();
            services.Configure<EmailSettings>(configuration.GetSection("Email"));
            services.Configure<NotificationSettings>(configuration.GetSection("Notifications"));
            services.Configure<LoggingSettings>(configuration.GetSection("Logging"));
            services.Configure<BackupSettings>(configuration.GetSection("Backup"));
            services.Configure<SecuritySettings>(configuration.GetSection("Security"));
            services.Configure<UiSettings>(configuration.GetSection("UI"));
            services.Configure<UpdateSettings>(configuration.GetSection("Update"));
            services.Configure<TelemetrySettings>(configuration.GetSection("Telemetry"));
            services.AddSingleton(appSettings.Telemetry);
            services.AddSingleton(appSettings.ProductAnalytics);
            services.Configure<ProductAnalyticsSettings>(configuration.GetSection("ProductAnalytics"));

            // OpenTelemetry tracing — registered μόνο αν είναι enabled.
            // Όταν Exporter=console, γράφει spans στο Debug output (χρήσιμο σε dev).
            // Όταν Exporter=otlp, τα στέλνει σε OTEL Collector / Jaeger / Tempo.
            if (appSettings.Telemetry.Enabled)
            {
                services.AddOpenTelemetry()
                    .ConfigureResource(r => r
                        .AddService(
                            serviceName: AppTelemetry.ServiceName,
                            serviceVersion: System.Reflection.Assembly
                                .GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0",
                            serviceInstanceId: System.Environment.MachineName))
                    .WithTracing(t =>
                    {
                        t.SetSampler(new TraceIdRatioBasedSampler(
                            System.Math.Clamp(appSettings.Telemetry.SamplingRatio, 0.0, 1.0)));
                        t.AddSource(AppTelemetry.ActivitySourceName);

                        if (string.Equals(appSettings.Telemetry.Exporter, "otlp",
                            System.StringComparison.OrdinalIgnoreCase))
                        {
                            t.AddOtlpExporter(opts =>
                            {
                                if (!string.IsNullOrWhiteSpace(appSettings.Telemetry.OtlpEndpoint))
                                    opts.Endpoint = new System.Uri(appSettings.Telemetry.OtlpEndpoint);
                                opts.Protocol = string.Equals(
                                    appSettings.Telemetry.OtlpProtocol, "httpprotobuf",
                                    System.StringComparison.OrdinalIgnoreCase)
                                    ? OpenTelemetry.Exporter.OtlpExportProtocol.HttpProtobuf
                                    : OpenTelemetry.Exporter.OtlpExportProtocol.Grpc;
                            });
                        }
                        else
                        {
                            t.AddConsoleExporter();
                        }
                    });
            }

            // Core abstractions → concrete adapters.
            services.AddSingleton<ICredentialProtector>(_ => CredentialProtection.Protector);
            services.AddSingleton<IAuthService, AuthServiceAdapter>();
            services.AddSingleton<IClientService, ClientServiceAdapter>();
            services.AddSingleton<IObligationsService, ObligationsServiceAdapter>();
            services.AddSingleton<IDocumentsService, DocumentsServiceAdapter>();
            services.AddSingleton<IBackupService, BackupServiceAdapter>();
            services.AddSingleton<IDialogService, WpfDialogService>();
            services.AddSingleton<INotificationService, NotificationService>();
            services.AddSingleton<IReportService, ReportService>();
            services.AddSingleton<IThemeService, ThemeService>();
            services.AddSingleton<IPermissionService, PermissionService>();
            services.AddSingleton<ILocalizationService, LocalizationService>();
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
            services.AddSingleton<ObligationsNotificationService>();
            services.AddHostedService(sp => sp.GetRequiredService<ObligationsNotificationService>());
            services.AddSingleton<IClientReadRepository, ClientReadRepository>();
            services.AddSingleton<IObligationsReadRepository, ObligationsReadRepository>();
            services.AddSingleton<IUpdateService, VelopackUpdateService>();
            services.AddSingleton<ProductAnalyticsHostedService>();
            services.AddHostedService(sp => sp.GetRequiredService<ProductAnalyticsHostedService>());

            // ViewModels. Transient ώστε κάθε Window/Page να παίρνει καθαρή κατάσταση.
            services.AddTransient<LoginViewModel>();
            services.AddTransient<ClientViewModel>();
            services.AddTransient<ObligationViewModel>();
            services.AddTransient<DocumentViewModel>();
            services.AddTransient<DashboardViewModel>();
            services.AddTransient<ReportsViewModel>();
            services.AddTransient<SettingsViewModel>();

            return services;
        }
    }
}
