using System;
using System.IO;
using Kronos.Services;

namespace Kronos.Tests.Integration
{
    /// <summary>
    /// Reusable fixture για integration tests που χρειάζονται πραγματική SQLite.
    /// Κάθε instance δημιουργεί μοναδικό temp directory, το ορίζει ως
    /// <see cref="AppPaths"/> root, και τρέχει <see cref="DatabaseService.InitializeDatabase"/>.
    /// Κατά τη διάθεση, ο φάκελος καθαρίζεται και το AppPaths επαναφέρεται.
    ///
    /// <para>
    /// <b>Σημαντικό:</b> οι tests που χρησιμοποιούν αυτό το fixture ΔΕΝ πρέπει να
    /// τρέχουν παράλληλα (AppPaths root είναι global static). Χρησιμοποιούμε xUnit
    /// <c>[Collection]</c> ώστε όλες οι integration suites να μοιράζονται ένα
    /// collection και να σειραιοποιούνται.
    /// </para>
    /// </summary>
    public sealed class SqliteTestFixture : IDisposable
    {
        public string TempRoot { get; }

        public SqliteTestFixture()
        {
            TempRoot = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(TempRoot);

            AppPaths.UseTestRoot(TempRoot);
            AppPaths.EnsureDirectories();
            DatabaseService.InitializeDatabase();
        }

        public void Dispose()
        {
            try
            {
                // SQLite connection pooling μπορεί να κρατάει handles — clear pool:
                System.Data.SQLite.SQLiteConnection.ClearAllPools();

                if (Directory.Exists(TempRoot))
                {
                    Directory.Delete(TempRoot, recursive: true);
                }
            }
            catch
            {
                // Non-fatal: το OS θα καθαρίσει το temp folder αργότερα.
            }
            finally
            {
                AppPaths.ResetToDefault();
            }
        }
    }

    /// <summary>Σειριοποίηση όλων των integration tests (κοινό filesystem + static paths).</summary>
    [CollectionDefinition("Sqlite integration")]
    public sealed class SqliteIntegrationCollection : ICollectionFixture<SqliteTestFixture>
    {
    }
}
