using System;
using System.IO;
using System.Linq;
using DbUp;
using DbUp.Engine;
using DbUp.ScriptProviders;

namespace Kronos.Services
{
    /// <summary>
    /// Εκτελεί versioned SQL migrations πάνω στη βάση χρησιμοποιώντας DbUp.
    ///
    /// Εκτελείται ΜΕΤΑ τον <see cref="DatabaseService.InitializeDatabase"/> ώστε
    /// να εξασφαλιστεί ότι τα βασικά tables υπάρχουν. Τα scripts ζουν στον
    /// φάκελο <c>Resources/Migrations</c> (content files, copy-to-output) και
    /// παίρνονται αριθμημένα, lexicographically. Το DbUp δημιουργεί τον πίνακα
    /// <c>SchemaVersions</c> ώστε να τρέχει κάθε migration μόνο μία φορά.
    /// </summary>
    public static class MigrationRunner
    {
        private static readonly object _initLock = new();
        private static bool _providerInitialized;

        /// <summary>
        /// Microsoft.Data.Sqlite (μέσω dbup-sqlite) χρησιμοποιεί SQLitePCLRaw που
        /// απαιτεί explicit provider registration. Το καλούμε lazy και thread-safe.
        /// </summary>
        private static void EnsureSqlitePclProviderInitialized()
        {
            if (_providerInitialized) return;
            lock (_initLock)
            {
                if (_providerInitialized) return;
                try { SQLitePCL.Batteries_V2.Init(); }
                catch (Exception ex) { AppLog.Warn("SQLitePCL init failed: {Err}", ex.Message); }
                _providerInitialized = true;
            }
        }

        public sealed class MigrationOutcome
        {
            public bool Success { get; init; }
            public string[] ScriptsExecuted { get; init; } = Array.Empty<string>();
            public string? ErrorMessage { get; init; }
        }

        /// <summary>
        /// Τρέχει όλα τα pending migrations. Επιστρέφει outcome με τα scripts
        /// που εκτελέστηκαν. Δεν πετάει exception — αν αποτύχει το migration
        /// ενημερώνει το outcome και logάρει, ώστε να μπορεί ο caller να
        /// αποφασίσει πώς θα αντιδράσει (π.χ. abort startup).
        /// </summary>
        public static MigrationOutcome RunPending(string? migrationsDirectory = null)
        {
            EnsureSqlitePclProviderInitialized();

            var scriptsDir = migrationsDirectory ?? ResolveDefaultScriptsDirectory();
            if (!Directory.Exists(scriptsDir))
            {
                AppLog.Info("MigrationRunner: no scripts directory found at {Path}", scriptsDir);
                return new MigrationOutcome { Success = true };
            }

            // SQLite δεν επιτρέπει concurrent writers — κλείνουμε pooled connections
            // ώστε να μη μείνουν stale handles.
            // Το dbup-sqlite χρησιμοποιεί Microsoft.Data.Sqlite, το οποίο ΔΕΝ
            // δέχεται το κλειδί "Version=3;" του System.Data.SQLite. Φτιάχνουμε
            // καθαρό connection string με μόνο το "Data Source=...".
            var cleanConnStr = $"Data Source={AppPaths.DbPath}";

            var upgrader = DeployChanges.To
                .SqliteDatabase(cleanConnStr)
                .WithScriptsFromFileSystem(scriptsDir, new FileSystemScriptOptions
                {
                    IncludeSubDirectories = false,
                    Filter = path => path.EndsWith(".sql", StringComparison.OrdinalIgnoreCase),
                })
                .LogToTrace()
                .WithTransactionPerScript()
                .Build();

            try
            {
                // SQLite file-level locks κρατιούνται από pooled connections του
                // System.Data.SQLite. Τα κλείνουμε πριν το upgrade ώστε να μη
                // blockαριστεί το Microsoft.Data.Sqlite που χρησιμοποιεί το DbUp.
                try { System.Data.SQLite.SQLiteConnection.ClearAllPools(); } catch { }

                var result = upgrader.PerformUpgrade();
                var executed = result.Scripts?.Select(s => s.Name).ToArray() ?? Array.Empty<string>();

                if (!result.Successful)
                {
                    var errMsg = result.Error?.ToString() ?? "Unknown migration error";
                    AppLog.Error(result.Error, "MigrationRunner: upgrade failed after {Count} scripts — {Error}",
                        executed.Length, errMsg);
                    return new MigrationOutcome
                    {
                        Success = false,
                        ScriptsExecuted = executed,
                        ErrorMessage = errMsg,
                    };
                }

                if (executed.Length > 0)
                    AppLog.Info("MigrationRunner: applied {Count} new script(s): {Scripts}",
                        executed.Length, string.Join(", ", executed));
                else
                    AppLog.Debug("MigrationRunner: database already up-to-date");

                return new MigrationOutcome
                {
                    Success = true,
                    ScriptsExecuted = executed,
                };
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "MigrationRunner: unexpected error");
                return new MigrationOutcome
                {
                    Success = false,
                    ErrorMessage = ex.Message,
                };
            }
        }

        private static string ResolveDefaultScriptsDirectory()
        {
            // Πρώτος τόπος: δίπλα στο assembly (Content files από publish output).
            var baseDir = AppContext.BaseDirectory;
            var candidate = Path.Combine(baseDir, "Resources", "Migrations");
            if (Directory.Exists(candidate)) return candidate;

            // Fallback: αναζήτηση upwards στο filesystem (dev/test scenario).
            try
            {
                var dir = new DirectoryInfo(baseDir);
                for (int i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
                {
                    var test = Path.Combine(dir.FullName, "Resources", "Migrations");
                    if (Directory.Exists(test)) return test;
                }
            }
            catch { /* best effort */ }

            return candidate;
        }
    }
}
