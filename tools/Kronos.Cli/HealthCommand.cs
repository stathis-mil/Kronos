using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Kronos.Cli
{
    /// <summary>
    /// Δύο λειτουργίες:
    ///   • <c>kronos health</c> — τρέχει ένα one-shot health check (DB connectivity,
    ///     path readability) και επιστρέφει exit code 0/1 + JSON στο stdout.
    ///   • <c>kronos healthz --port NNNN</c> — σηκώνει minimal HTTP server
    ///     που εκθέτει GET /healthz (επιστρέφει 200/503 + JSON body) και
    ///     GET /ready (ίδιο contract). Ιδανικό για container/K8s probes.
    /// </summary>
    public static class HealthCommand
    {
        public static int RunOneShot(Dictionary<string, string> args)
        {
            var dataDir = ResolveDataDir(args);
            var report = BuildReport(dataDir);

            Console.WriteLine(JsonSerializer.Serialize(report,
                new JsonSerializerOptions { WriteIndented = true }));

            return report.Status == "healthy" ? 0 : 1;
        }

        public static int RunServer(Dictionary<string, string> args)
        {
            if (!args.TryGetValue("port", out var portStr) || !int.TryParse(portStr, out var port))
                port = 8080;
            var dataDir = ResolveDataDir(args);

            // --bind default: "localhost" (δεν απαιτεί urlacl σε Windows). Για
            // container/K8s deployments βάλτε --bind + (όλα τα interfaces).
            if (!args.TryGetValue("bind", out var bind) || string.IsNullOrWhiteSpace(bind))
                bind = "localhost";

            using var listener = new HttpListener();
            listener.Prefixes.Add($"http://{bind}:{port}/");

            try
            {
                listener.Start();
            }
            catch (HttpListenerException ex)
            {
                Console.Error.WriteLine(
                    $"error: failed to bind to {bind}:{port}: {ex.Message}. " +
                    "Για wildcard binding σε Windows χρειάζεται admin/urlacl. " +
                    "Σε containers συνιστάται --bind + --port 8080.");
                return 2;
            }

            Console.WriteLine($"kronos healthz listening on http://{bind}:{port}/healthz  (data-dir: {dataDir})");

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                Console.WriteLine("Shutting down...");
                try { listener.Stop(); } catch { }
                cts.Cancel();
            };

            try
            {
                while (!cts.IsCancellationRequested)
                {
                    var contextTask = listener.GetContextAsync();
                    try { contextTask.Wait(cts.Token); }
                    catch (OperationCanceledException) { break; }

                    var ctx = contextTask.Result;
                    _ = Task.Run(() => HandleRequest(ctx, dataDir));
                }
            }
            finally
            {
                try { listener.Stop(); } catch { }
            }

            return 0;
        }

        private static void HandleRequest(HttpListenerContext ctx, string dataDir)
        {
            try
            {
                var path = ctx.Request.Url?.AbsolutePath?.TrimEnd('/') ?? "";
                switch (path.ToLowerInvariant())
                {
                    case "/healthz":
                    case "/ready":
                    case "/health":
                    {
                        var report = BuildReport(dataDir);
                        ctx.Response.StatusCode = report.Status == "healthy" ? 200 : 503;
                        ctx.Response.ContentType = "application/json";
                        var body = JsonSerializer.SerializeToUtf8Bytes(report);
                        ctx.Response.ContentLength64 = body.Length;
                        ctx.Response.OutputStream.Write(body, 0, body.Length);
                        break;
                    }
                    default:
                    {
                        ctx.Response.StatusCode = 404;
                        var msg = Encoding.UTF8.GetBytes("not found");
                        ctx.Response.OutputStream.Write(msg, 0, msg.Length);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                try
                {
                    ctx.Response.StatusCode = 500;
                    var body = Encoding.UTF8.GetBytes(ex.Message);
                    ctx.Response.OutputStream.Write(body, 0, body.Length);
                }
                catch { /* client gone */ }
            }
            finally
            {
                try { ctx.Response.Close(); } catch { }
            }
        }

        public static HealthReport BuildReport(string dataDir)
        {
            var checks = new List<HealthCheck>();

            // 1) Data dir readability.
            var dataDirOk = Directory.Exists(dataDir);
            checks.Add(new HealthCheck("data_dir",
                dataDirOk ? "pass" : "fail",
                dataDirOk ? $"exists ({dataDir})" : $"missing: {dataDir}"));

            // 2) DB file existence + opens.
            var dbPath = Path.Combine(dataDir, "taxsystem.db");
            bool dbOk = false;
            string dbMessage;
            long clientCount = 0;
            if (!File.Exists(dbPath))
            {
                dbMessage = $"db file missing: {dbPath}";
            }
            else
            {
                try
                {
                    // read-only mode ώστε να μη ταράξουμε WAL.
                    using var conn = new SQLiteConnection(
                        $"Data Source={dbPath};Version=3;Read Only=True;");
                    conn.Open();
                    using var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Clients", conn);
                    clientCount = Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
                    dbOk = true;
                    dbMessage = $"ok (clients={clientCount})";
                }
                catch (Exception ex)
                {
                    dbMessage = $"open failed: {ex.Message}";
                }
            }
            checks.Add(new HealthCheck("database", dbOk ? "pass" : "fail", dbMessage));

            // 3) Disk space sanity (1 GB ελάχιστο για τα backups).
            bool diskOk = true;
            string diskMsg = "n/a";
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(dataDir) ?? dataDir);
                var freeMb = drive.AvailableFreeSpace / 1024 / 1024;
                diskOk = freeMb > 200;
                diskMsg = $"free={freeMb}MB";
            }
            catch (Exception ex) { diskMsg = ex.Message; }
            checks.Add(new HealthCheck("disk_space", diskOk ? "pass" : "warn", diskMsg));

            var overallOk = dataDirOk && dbOk; // disk είναι warn, όχι hard fail

            return new HealthReport(
                Status: overallOk ? "healthy" : "unhealthy",
                Timestamp: DateTime.UtcNow.ToString("O"),
                Version: System.Reflection.Assembly.GetExecutingAssembly()
                    .GetName().Version?.ToString() ?? "?",
                DataDir: dataDir,
                Checks: checks);
        }

        private static string ResolveDataDir(Dictionary<string, string> args)
        {
            if (args.TryGetValue("data-dir", out var v) && !string.IsNullOrWhiteSpace(v))
                return Path.GetFullPath(v);

            var env = Environment.GetEnvironmentVariable("KRONOS_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);

            return Path.Combine(Environment.CurrentDirectory, "data");
        }

        public sealed record HealthCheck(string Name, string Status, string Message);
        public sealed record HealthReport(
            string Status,
            string Timestamp,
            string Version,
            string DataDir,
            IReadOnlyList<HealthCheck> Checks);
    }
}
