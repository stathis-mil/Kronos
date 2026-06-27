# Kronos.Cli — Headless CLI

Cross-platform (`net8.0`, Linux + Windows + macOS) εργαλείο για scheduled
ή manual εξαγωγή backup χωρίς το WPF UI.

## Build & run τοπικά

```bash
dotnet build tools/Kronos.Cli -c Release
./tools/Kronos.Cli/bin/Release/net8.0/Kronos.Cli backup-export \
    --data-dir "$HOME/AppData/Local/Kronos" \
    --output ~/backups/kronos_$(date +%F).zip
```

## Docker

```bash
# Build
docker build -f tools/Kronos.Cli/Dockerfile -t kronos:latest .

# Run σε one-shot (scheduled από cron/Kubernetes Job)
docker run --rm \
    -v /srv/kronos/data:/app/data:ro \
    -v /srv/kronos/backups:/app/backups \
    -e KRONOS_OUTPUT_DIR=/app/backups \
    kronos:latest backup-export --data-dir /app/data
```

## Cron example (Linux)

```
# /etc/cron.d/kronos-backup
0 2 * * * root docker run --rm \
    -v /srv/kronos/data:/app/data:ro \
    -v /srv/kronos/backups:/app/backups \
    -e KRONOS_OUTPUT_DIR=/app/backups \
    kronos:latest backup-export --data-dir /app/data
```

## Commands

| Command          | Περιγραφή                                 |
|------------------|-------------------------------------------|
| `backup-export`  | ZIP export του db + Documents             |
| `version`        | Εκτύπωση έκδοσης                          |
| `help`           | Εμφάνιση usage                            |

## Environment fallbacks

- `KRONOS_DATA_DIR` ↔ `--data-dir`
- `KRONOS_OUTPUT_DIR` ↔ parent folder για auto-named output file

## Exit codes

- `0` επιτυχία
- `1` γενικό σφάλμα
- `2` λάθος argument (missing/invalid)
- `3` δεν βρέθηκε η βάση δεδομένων
