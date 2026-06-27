using System;
using System.IO;
using System.IO.Compression;
using Kronos.Cli;

// ==========================================================================
//  kronos — Headless CLI for Kronos
//
//  Cross-platform (net8.0, no WPF deps). Κατάλληλο για:
//   • Scheduled backups σε Linux containers (Docker + cron/systemd)
//   • CI jobs που κάνουν backup ή export πριν από deploys
//   • Manual DR exports από admins χωρίς να ανοίγουν GUI
//
//  Commands:
//   backup-export  --data-dir <path> --output <file.zip>
//   version
//   help
// ==========================================================================

try
{
    return CliRouter.Run(args);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    return 1;
}
