namespace Kronos.Services
{
    /// <summary>
    /// Ρυθμίσεις OpenTelemetry tracing exporter. Αν <see cref="Enabled"/> είναι false
    /// (default), δεν γίνεται καν registration του exporter — μηδενικό overhead.
    /// </summary>
    public sealed class TelemetrySettings
    {
        public bool Enabled { get; set; } = false;

        /// <summary>"console" ή "otlp".</summary>
        public string Exporter { get; set; } = "console";

        /// <summary>Για OTLP (π.χ. http://localhost:4317 για gRPC, http://localhost:4318 για HTTP).</summary>
        public string? OtlpEndpoint { get; set; }

        /// <summary>"grpc" ή "httpprotobuf" (OTLP wire protocol).</summary>
        public string OtlpProtocol { get; set; } = "grpc";

        public double SamplingRatio { get; set; } = 1.0;
    }
}
