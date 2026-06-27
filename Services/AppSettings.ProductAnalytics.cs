namespace Kronos.Services
{
    /// <summary>
    /// Opt-in, ανώνυμη αναφορά εκκίνησης (χωρίς PII) προς custom HTTP endpoint
    /// για adoption metrics. Default: <see cref="Enabled"/> = false.
    /// </summary>
    public sealed class ProductAnalyticsSettings
    {
        public bool Enabled { get; set; } = false;

        /// <summary>HTTPS URL που αποδέχεται JSON POST (application/json).</summary>
        public string? EndpointUrl { get; set; }

        public int TimeoutSeconds { get; set; } = 5;
    }
}
