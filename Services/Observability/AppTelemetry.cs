using System;
using System.Diagnostics;

namespace Kronos.Services
{
    /// <summary>
    /// Κεντρικό σημείο για tracing spans — χρησιμοποιείται από services ώστε
    /// να πλαισιώνουν business operations με <see cref="Activity"/>.
    ///
    /// Η εξαγωγή (export) γίνεται από τον OpenTelemetry builder αν είναι
    /// ρυθμισμένο κάποιο exporter (Console ή OTLP). Αν όχι, οι activities
    /// υπάρχουν αλλά δεν εξάγονται — δεν έχουν μετρήσιμο κόστος πέρα από
    /// μια υπόθεση εγγραφής TraceId/SpanId στα Serilog logs.
    /// </summary>
    public static class AppTelemetry
    {
        public const string ServiceName = "Kronos";
        public const string ActivitySourceName = "Kronos";

        /// <summary>
        /// Ο μοναδικός ActivitySource της εφαρμογής. Οι callers ξεκινούν spans
        /// μέσω <see cref="StartActivity"/> με semantic names (π.χ. "Clients.Create").
        /// </summary>
        public static readonly ActivitySource Source = new(ActivitySourceName);

        /// <summary>
        /// Βοηθός για σύντομη χρήση: <c>using var _ = AppTelemetry.StartActivity("Backup.Export");</c>.
        /// Επιστρέφει null αν κανείς listener δεν έχει subscribe — no-op.
        /// </summary>
        public static Activity? StartActivity(
            string name,
            ActivityKind kind = ActivityKind.Internal) =>
            Source.StartActivity(name, kind);

        public static void AddTag(Activity? activity, string key, object? value)
        {
            if (activity is null) return;
            activity.SetTag(key, value);
        }

        public static void RecordException(Activity? activity, Exception ex)
        {
            if (activity is null) return;
            activity.SetTag("error", true);
            activity.SetTag("error.type", ex.GetType().FullName);
            activity.SetTag("error.message", ex.Message);
            activity.SetStatus(ActivityStatusCode.Error, ex.Message);
        }
    }
}
