using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Opt-in: ένα ανώνυμο POST κατά την εκκίνηση (adoption / health metrics backend).
    /// </summary>
    public sealed class ProductAnalyticsHostedService : IHostedService
    {
        private readonly AppSettings _settings;

        public ProductAnalyticsHostedService(AppSettings settings)
        {
            _settings = settings;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            var o = _settings.ProductAnalytics;
            if (!o.Enabled || string.IsNullOrWhiteSpace(o.EndpointUrl))
                return Task.CompletedTask;

            _ = Task.Run(() => SendOnceAsync(o, cancellationToken), cancellationToken);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        private static async Task SendOnceAsync(ProductAnalyticsSettings o, CancellationToken ct)
        {
            var url = o.EndpointUrl?.Trim();
            if (string.IsNullOrEmpty(url))
                return;
            try
            {
                using var client = new HttpClient
                {
                    Timeout = TimeSpan.FromSeconds(Math.Clamp(o.TimeoutSeconds, 1, 60)),
                };
                var ver = typeof(Kronos.App).Assembly.GetName().Version?.ToString() ?? "?";
                var payload = new
                {
                    app = "Kronos",
                    v = ver,
                    i = AnonymousInstallId(),
                };
                var json = JsonSerializer.Serialize(payload);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                await client.PostAsync(url, content, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppLog.Debug("Product analytics: {Error}", ex.Message);
            }
        }

        /// <summary>Σταθερό ανώνυμο id ανά μηχάνημα (χωρίς username / email).</summary>
        private static string AnonymousInstallId()
        {
            var s = Environment.MachineName + "|" + Environment.OSVersion;
            var h = SHA256.HashData(Encoding.UTF8.GetBytes(s));
            return Convert.ToHexString(h, 0, 8).ToLowerInvariant();
        }
    }
}
