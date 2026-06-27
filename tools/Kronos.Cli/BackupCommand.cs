using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace Kronos.Cli
{
    /// <summary>
    /// Headless backup command.
    ///
    /// Αναπαράγει τη λογική του <c>BackupService.ExportToZipAsync</c> της κύριας
    /// εφαρμογής, αλλά τελείως cross-platform: δεν εξαρτάται από System.Data.SQLite
    /// fluent features — απλώς zip-άρει το αρχείο της βάσης (copy) και τον
    /// φάκελο Documents. Το SQLite WAL checkpoint δεν γίνεται, οπότε
    /// προτιμώνται application shutdowns πριν το backup.
    /// </summary>
    internal static class BackupCommand
    {
        public static int Run(Dictionary<string, string> args)
        {
            var dataDir = args.GetValueOrDefault("data-dir")
                          ?? Environment.GetEnvironmentVariable("KRONOS_DATA_DIR");

            if (string.IsNullOrWhiteSpace(dataDir))
            {
                Console.Error.WriteLine("error: --data-dir is required (or KRONOS_DATA_DIR env var)");
                return 2;
            }

            if (!Directory.Exists(dataDir))
            {
                Console.Error.WriteLine($"error: data-dir does not exist: {dataDir}");
                return 2;
            }

            var dbPath = Path.Combine(dataDir, "Data", "taxsystem.db");
            if (!File.Exists(dbPath))
            {
                // Προσπάθησε και στο root του data-dir (κάποιες εγκαταστάσεις).
                var alt = Path.Combine(dataDir, "taxsystem.db");
                if (File.Exists(alt)) dbPath = alt;
                else
                {
                    Console.Error.WriteLine($"error: database not found at {dbPath}");
                    return 3;
                }
            }

            var output = args.GetValueOrDefault("output");
            if (string.IsNullOrWhiteSpace(output))
            {
                var outputRoot = Environment.GetEnvironmentVariable("KRONOS_OUTPUT_DIR")
                                 ?? Path.Combine(dataDir, "Backups");
                Directory.CreateDirectory(outputRoot);
                output = Path.Combine(outputRoot, $"backup_{DateTime.UtcNow:yyyyMMdd_HHmmss}.zip");
            }

            var outputDir = Path.GetDirectoryName(output);
            if (!string.IsNullOrWhiteSpace(outputDir)) Directory.CreateDirectory(outputDir);

            if (File.Exists(output)) File.Delete(output);

            var startUtc = DateTime.UtcNow;
            using (var zipStream = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: false))
            {
                AddFile(archive, dbPath, "taxsystem.db");
                AddMetadata(archive, "metadata.json", dbPath);

                var docsDir = Path.Combine(dataDir, "Documents");
                if (Directory.Exists(docsDir))
                {
                    foreach (var file in Directory.EnumerateFiles(docsDir, "*", SearchOption.AllDirectories))
                    {
                        var relative = Path.GetRelativePath(docsDir, file).Replace('\\', '/');
                        AddFile(archive, file, "Documents/" + relative);
                    }
                }
            }

            var elapsed = DateTime.UtcNow - startUtc;
            var info = new FileInfo(output);
            Console.WriteLine($"OK  backup={output}  size={info.Length / 1024} KB  elapsed={elapsed.TotalSeconds:F1}s");
            return 0;
        }

        private static void AddFile(ZipArchive archive, string sourcePath, string entryName)
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            entry.LastWriteTime = new DateTimeOffset(File.GetLastWriteTimeUtc(sourcePath));
            using var src = File.OpenRead(sourcePath);
            using var dst = entry.Open();
            src.CopyTo(dst);
        }

        private static void AddMetadata(ZipArchive archive, string entryName, string dbPath)
        {
            var payload = new
            {
                schema = 1,
                createdUtc = DateTime.UtcNow.ToString("O"),
                source = "kronos-cli",
                dbSizeBytes = new FileInfo(dbPath).Length,
            };
            var bytes = JsonSerializer.SerializeToUtf8Bytes(payload,
                new JsonSerializerOptions { WriteIndented = true });
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            using var dst = entry.Open();
            dst.Write(bytes, 0, bytes.Length);
        }
    }
}
