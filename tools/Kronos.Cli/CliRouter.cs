using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Kronos.Cli
{
    internal static class CliRouter
    {
        public static int Run(string[] args)
        {
            if (args.Length == 0)
            {
                PrintHelp();
                return 0;
            }

            var command = args[0].ToLowerInvariant();
            var rest = ParseArgs(args, skip: 1);

            return command switch
            {
                "backup-export" => BackupCommand.Run(rest),
                "health"        => HealthCommand.RunOneShot(rest),
                "healthz"       => HealthCommand.RunServer(rest),
                "version"       => PrintVersion(),
                "help" or "-h" or "--help" => PrintHelp(),
                _ => UnknownCommand(command),
            };
        }

        /// <summary>Parse --key value και --flag ως απλό dictionary (lowercase keys).</summary>
        public static Dictionary<string, string> ParseArgs(string[] args, int skip = 0)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = skip; i < args.Length; i++)
            {
                var a = args[i];
                if (a.StartsWith("--"))
                {
                    var key = a[2..];
                    var value = (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                        ? args[++i]
                        : "true";
                    dict[key] = value;
                }
            }
            return dict;
        }

        private static int PrintVersion()
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "?";
            Console.WriteLine($"kronos v{v}");
            return 0;
        }

        private static int PrintHelp()
        {
            Console.WriteLine("kronos — Kronos headless CLI");
            Console.WriteLine();
            Console.WriteLine("Usage:");
            Console.WriteLine("  kronos backup-export --data-dir <path> [--output <file.zip>]");
            Console.WriteLine("  kronos health        --data-dir <path>");
            Console.WriteLine("  kronos healthz       --data-dir <path> [--port 8080]");
            Console.WriteLine("  kronos version");
            Console.WriteLine("  kronos help");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("  --data-dir <path>    Directory containing taxsystem.db and Documents/ (required)");
            Console.WriteLine("  --output <file>      Output zip path (default: <data-dir>/Backups/backup_<timestamp>.zip)");
            Console.WriteLine("  --port <n>           Port για healthz HTTP server (default: 8080)");
            Console.WriteLine();
            Console.WriteLine("Environment variables (fallback για missing flags):");
            Console.WriteLine("  KRONOS_DATA_DIR     = --data-dir");
            Console.WriteLine("  KRONOS_OUTPUT_DIR   = default parent για --output");
            return 0;
        }

        private static int UnknownCommand(string cmd)
        {
            Console.Error.WriteLine($"error: unknown command '{cmd}'");
            PrintHelp();
            return 1;
        }
    }
}
