# syntax=docker/dockerfile:1.7
# =========================================================================
#  Kronos CLI — Docker image
#
#  Use case: scheduled backups σε Linux server. Mount-άρεις το data-dir
#  (που περιέχει Data/taxsystem.db και Documents/) και τρέχεις:
#
#    docker run --rm \
#      -v /srv/kronos/data:/app/data \
#      -v /srv/kronos/backups:/app/backups \
#      -e KRONOS_OUTPUT_DIR=/app/backups \
#      kronos:latest backup-export --data-dir /app/data
# =========================================================================

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy only the CLI project (cross-platform, δεν χρειάζεται WPF)
COPY tools/Kronos.Cli/ ./Kronos.Cli/

WORKDIR /src/Kronos.Cli
RUN dotnet restore
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=true

# --- Runtime image ---
FROM mcr.microsoft.com/dotnet/runtime:8.0 AS runtime
WORKDIR /app

# SQLite native lib (linux-x64) έρχεται μέσω του NuGet package αυτόματα
# αν υπάρχει στο publish folder. Προσθέτουμε tzdata για σωστό timestamp σε CRON.
RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata ca-certificates \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

# Healthcheck: αν το container τρέχει ως "healthz" server, ο K8s probe θα
# επικοινωνήσει απευθείας με το :8080. Εδώ απλά ελέγχουμε ότι το binary
# απαντά στο `version` command.
HEALTHCHECK --interval=5m --timeout=10s --start-period=5s --retries=3 \
    CMD /app/Kronos.Cli version || exit 1

# Expose default healthz port (override με --port).
EXPOSE 8080

ENTRYPOINT ["/app/Kronos.Cli"]
CMD ["help"]
