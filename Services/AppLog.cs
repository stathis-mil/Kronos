using System;
using System.IO;
using Serilog;
using Serilog.Events;

namespace Kronos.Services
{
    /// <summary>
    /// Κεντρικός logger της εφαρμογής βασισμένος σε Serilog.
    /// Γράφει σε rolling file στο <see cref="AppPaths.LogsDir"/> και στο Debug output.
    /// </summary>
    public static class AppLog
    {
        private static ILogger _logger = Serilog.Core.Logger.None;
        private static bool _initialized;
        private static readonly object _initLock = new();

        public static ILogger Logger => _logger;

        public static void Initialize(LoggingSettings? settings = null)
        {
            if (_initialized) return;
            lock (_initLock)
            {
                if (_initialized) return;

                settings ??= new LoggingSettings();

                try
                {
                    Directory.CreateDirectory(AppPaths.LogsDir);
                }
                catch
                {
                    // Αν αποτύχει το LocalAppData, ο File sink θα αποτύχει σιωπηλά.
                }

                var logFilePath = Path.Combine(AppPaths.LogsDir, "app-.log");
                var minLevel = ParseLevel(settings.MinimumLevel);

                _logger = new LoggerConfiguration()
                    .MinimumLevel.Is(minLevel)
                    .MinimumLevel.Override("System", LogEventLevel.Warning)
                    .Enrich.WithProperty("AppVersion", GetAppVersion())
                    // Context enrichment: κάνει πολύ πιο ανιχνεύσιμα τα logs σε
                    // multi-machine/multi-user deployments.
                    .Enrich.WithMachineName()
                    .Enrich.WithEnvironmentUserName()
                    .Enrich.WithProcessId()
                    .Enrich.WithThreadId()
                    // Correlation με OpenTelemetry (TraceId/SpanId) — αν δεν
                    // υπάρχει ενεργό Activity, γράφει κενά strings.
                    .Enrich.With<OtelTraceEnricher>()
                    .WriteTo.Debug()
                    .WriteTo.File(
                        path: logFilePath,
                        rollingInterval: RollingInterval.Day,
                        retainedFileCountLimit: settings.RetainedFileCountLimit,
                        fileSizeLimitBytes: Math.Max(1, settings.FileSizeLimitMB) * 1024L * 1024L,
                        rollOnFileSizeLimit: true,
                        shared: true,
                        outputTemplate:
                            "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] " +
                            "[{MachineName}/{ProcessId}/{ThreadId}] " +
                            "[trace={TraceId} span={SpanId}] {Message:lj} " +
                            "{Properties:j}{NewLine}{Exception}")
                    .CreateLogger();

                Log.Logger = _logger;
                _initialized = true;
            }
        }

        private static LogEventLevel ParseLevel(string? level)
        {
            return level?.Trim().ToLowerInvariant() switch
            {
                "verbose" => LogEventLevel.Verbose,
                "debug" => LogEventLevel.Debug,
                "information" or "info" => LogEventLevel.Information,
                "warning" or "warn" => LogEventLevel.Warning,
                "error" => LogEventLevel.Error,
                "fatal" => LogEventLevel.Fatal,
                _ => LogEventLevel.Information,
            };
        }

        public static void Shutdown()
        {
            try
            {
                (Log.Logger as IDisposable)?.Dispose();
                (_logger as IDisposable)?.Dispose();
                Log.CloseAndFlush();
            }
            catch
            {
                // ignore
            }
        }

        public static void Info(string messageTemplate, params object?[] args) =>
            _logger.Information(messageTemplate, args);

        public static void Warn(string messageTemplate, params object?[] args) =>
            _logger.Warning(messageTemplate, args);

        public static void Error(Exception? ex, string messageTemplate, params object?[] args) =>
            _logger.Error(ex, messageTemplate, args);

        public static void Fatal(Exception? ex, string messageTemplate, params object?[] args) =>
            _logger.Fatal(ex, messageTemplate, args);

        public static void Debug(string messageTemplate, params object?[] args) =>
            _logger.Debug(messageTemplate, args);

        private static string GetAppVersion()
        {
            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                return asm.GetName().Version?.ToString() ?? "0.0.0";
            }
            catch
            {
                return "0.0.0";
            }
        }
    }
}
