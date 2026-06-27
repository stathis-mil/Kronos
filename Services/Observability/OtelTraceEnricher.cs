using System.Diagnostics;
using Serilog.Core;
using Serilog.Events;

namespace Kronos.Services
{
    /// <summary>
    /// Προσθέτει στα Serilog events τα TraceId/SpanId του τρέχοντος
    /// <see cref="Activity"/> (αν υπάρχει), ώστε τα logs να συσχετίζονται με spans
    /// που εξάγονται μέσω OpenTelemetry σε backend (π.χ. Jaeger/Tempo/OTEL Collector).
    /// </summary>
    public sealed class OtelTraceEnricher : ILogEventEnricher
    {
        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory pf)
        {
            var activity = Activity.Current;
            if (activity is null)
            {
                logEvent.AddPropertyIfAbsent(pf.CreateProperty("TraceId", string.Empty));
                logEvent.AddPropertyIfAbsent(pf.CreateProperty("SpanId", string.Empty));
                return;
            }

            logEvent.AddPropertyIfAbsent(pf.CreateProperty("TraceId", activity.TraceId.ToString()));
            logEvent.AddPropertyIfAbsent(pf.CreateProperty("SpanId", activity.SpanId.ToString()));
        }
    }
}
