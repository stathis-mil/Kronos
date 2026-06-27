using System;
using System.IO;
using System.Linq;

namespace Kronos.Services
{
    /// <summary>
    /// Κεντρικός resolver διαδρομών της εφαρμογής.
    /// Όλα τα δεδομένα (βάση, documents, backups, logs) αποθηκεύονται σε
    /// %LOCALAPPDATA%\Kronos ώστε η εφαρμογή να μπορεί να εγκατασταθεί
    /// σε read-only locations (π.χ. Program Files) χωρίς προβλήματα UAC.
    ///
    /// Κατά την πρώτη εκτέλεση μετά από αναβάθμιση, γίνεται αυτόματη μετακίνηση
    /// τυχόν δεδομένων είτε από τον παλιό φάκελο δίπλα στο εκτελέσιμο (BaseDirectory)
    /// είτε από τον προηγούμενο branded φάκελο <c>%LOCALAPPDATA%\TaxSystemClone</c>
    /// (pre-Kronos rebrand).
    ///
    /// Για integration tests, μπορεί να γίνει override του root μέσω
    /// <see cref="UseTestRoot(string)"/> — όλες οι παράγωγες διαδρομές
    /// υπολογίζονται δυναμικά ώστε κάθε test run να έχει isolated filesystem.
    /// </summary>
    public static class AppPaths
    {
        public const string AppFolderName = "Kronos";

        /// <summary>Προηγούμενος branded φάκελος (pre-rebrand). Χρησιμοποιείται μόνο για one-time migration.</summary>
        private const string LegacyAppFolderName = "TaxSystemClone";

        private static string _appDataRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppFolderName);

        public static string AppDataRoot => _appDataRoot;

        public static string DataDir      => Path.Combine(AppDataRoot, "Data");
        public static string DocumentsDir => Path.Combine(AppDataRoot, "Documents");
        public static string BackupsDir   => Path.Combine(AppDataRoot, "Backups");
        public static string LogsDir      => Path.Combine(AppDataRoot, "Logs");

        public static string DbPath           => Path.Combine(DataDir, "taxsystem.db");
        public static string ConnectionString => $"Data Source={DbPath};Version=3;";

        /// <summary>
        /// Test-only: αντικαθιστά το root ώστε η εφαρμογή/υπηρεσίες να γράφουν
        /// σε temp φάκελο. ΔΕΝ πρέπει να κληθεί από production code.
        /// </summary>
        public static void UseTestRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root))
                throw new ArgumentException("Root cannot be empty", nameof(root));
            _appDataRoot = root;
        }

        /// <summary>Επαναφορά στο default %LOCALAPPDATA%\Kronos (test cleanup).</summary>
        public static void ResetToDefault()
        {
            _appDataRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppFolderName);
        }

        /// <summary>
        /// Εφαρμόζει <c>%KRONOS_DATA_ROOT%</c> (λ.χ. isolated folder για E2E).
        /// Κλήση πριν το <see cref="EnsureDirectories"/>.
        /// </summary>
        public static void ApplyEnvironmentOverrides()
        {
            var r = Environment.GetEnvironmentVariable("KRONOS_DATA_ROOT");
            if (!string.IsNullOrWhiteSpace(r))
                _appDataRoot = r.Trim();
        }

        /// <summary>
        /// Δημιουργεί όλους τους απαραίτητους φακέλους και μεταφέρει τυχόν
        /// παλιά δεδομένα από το BaseDirectory (one-time migration).
        /// </summary>
        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(AppDataRoot);
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(DocumentsDir);
            Directory.CreateDirectory(BackupsDir);
            Directory.CreateDirectory(LogsDir);

            // Τα legacy migrations αφορούν αποκλειστικά το default production root.
            // Σε test mode (UseTestRoot), δεν πρέπει να «βλέπουμε» production data.
            if (IsDefaultRoot())
            {
                TryMigrateFromLegacyBrandFolder();
                TryMigrateFromBaseDirectory();
            }
        }

        private static bool IsDefaultRoot()
        {
            var defaultRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppFolderName);
            return string.Equals(_appDataRoot, defaultRoot, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Μεταφέρει δεδομένα από τον προηγούμενο branded φάκελο
        /// <c>%LOCALAPPDATA%\TaxSystemClone</c> στον νέο <c>%LOCALAPPDATA%\Kronos</c>.
        /// Τρέχει μόνο όταν ο νέος φάκελος είναι άδειος (first-run μετά το rebrand).
        /// </summary>
        private static void TryMigrateFromLegacyBrandFolder()
        {
            try
            {
                var legacyRoot = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    LegacyAppFolderName);

                if (!Directory.Exists(legacyRoot)) return;
                if (string.Equals(legacyRoot, AppDataRoot, StringComparison.OrdinalIgnoreCase)) return;

                var legacyDb = Path.Combine(legacyRoot, "Data", "taxsystem.db");
                if (File.Exists(legacyDb) && !File.Exists(DbPath))
                {
                    File.Copy(legacyDb, DbPath);
                }

                var legacyDocs = Path.Combine(legacyRoot, "Documents");
                if (Directory.Exists(legacyDocs) && IsDirectoryEmpty(DocumentsDir))
                {
                    CopyDirectory(legacyDocs, DocumentsDir);
                }

                var legacyBackups = Path.Combine(legacyRoot, "Backups");
                if (Directory.Exists(legacyBackups) && IsDirectoryEmpty(BackupsDir))
                {
                    CopyDirectory(legacyBackups, BackupsDir);
                }

                var legacyLogs = Path.Combine(legacyRoot, "Logs");
                if (Directory.Exists(legacyLogs) && IsDirectoryEmpty(LogsDir))
                {
                    CopyDirectory(legacyLogs, LogsDir);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AppPaths] Legacy brand migration failed (non-fatal): {ex.Message}");
            }
        }

        private static void TryMigrateFromBaseDirectory()
        {
            try
            {
                var legacyRoot = AppDomain.CurrentDomain.BaseDirectory;

                var legacyDb = Path.Combine(legacyRoot, "Data", "taxsystem.db");
                if (File.Exists(legacyDb) && !File.Exists(DbPath))
                {
                    File.Copy(legacyDb, DbPath);
                }

                var legacyDocs = Path.Combine(legacyRoot, "Documents");
                if (Directory.Exists(legacyDocs) && IsDirectoryEmpty(DocumentsDir))
                {
                    CopyDirectory(legacyDocs, DocumentsDir);
                }

                var legacyBackups = Path.Combine(legacyRoot, "Backups");
                if (Directory.Exists(legacyBackups) && IsDirectoryEmpty(BackupsDir))
                {
                    CopyDirectory(legacyBackups, BackupsDir);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AppPaths] Legacy migration failed (non-fatal): {ex.Message}");
            }
        }

        private static bool IsDirectoryEmpty(string path)
        {
            if (!Directory.Exists(path))
                return true;
            return !Directory.EnumerateFileSystemEntries(path).Any();
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, overwrite: false);
            }
            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                var destSubDir = Path.Combine(destDir, Path.GetFileName(dir));
                CopyDirectory(dir, destSubDir);
            }
        }
    }
}
