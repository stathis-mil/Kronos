using System;
using System.Threading;
using System.Threading.Tasks;
using Kronos.Services.Abstractions;
using Velopack;
using Velopack.Sources;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Τύλιγμα γύρω από το <see cref="UpdateManager"/> του Velopack.
    ///
    /// Το Velopack: static feed (SimpleWebSource) ή GitHub (GithubSource).
    /// Αν δεν έχει ρυθμιστεί τίποτα, no-op —
    /// παρέχει safe fallback που επιτρέπει στην app να τρέξει χωρίς update infra.
    /// </summary>
    public sealed class VelopackUpdateService : IUpdateService
    {
        private readonly UpdateSettings _settings;
        private readonly UpdateManager? _manager;
        private UpdateInfo? _latestUpdateInfo;

        public VelopackUpdateService(UpdateSettings settings)
        {
            _settings = settings;
            if (IsConfigured)
            {
                try
                {
                    IUpdateSource src;
                    if (!string.IsNullOrWhiteSpace(_settings.GithubRepoUrl))
                    {
                        src = new GithubSource(
                            _settings.GithubRepoUrl.Trim(),
                            _settings.GithubAccessToken ?? string.Empty,
                            _settings.GithubIncludePrerelease);
                    }
                    else
                    {
                        src = new SimpleWebSource(_settings.FeedUrl!.Trim());
                    }

                    _manager = new UpdateManager(src);
                }
                catch (Exception ex)
                {
                    AppLog.Warn("Velopack UpdateManager init failed: {Error}", ex.Message);
                    _manager = null;
                }
            }
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_settings.FeedUrl)
            || !string.IsNullOrWhiteSpace(_settings.GithubRepoUrl);

        public async Task<UpdateInfoResult> CheckForUpdateAsync(CancellationToken ct = default)
        {
            if (_manager is null)
            {
                return new UpdateInfoResult { UpdateAvailable = false };
            }

            try
            {
                var info = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
                _latestUpdateInfo = info;

                if (info is null)
                    return new UpdateInfoResult { UpdateAvailable = false };

                return new UpdateInfoResult
                {
                    UpdateAvailable = true,
                    NewVersion = info.TargetFullRelease?.Version?.ToString(),
                    ReleaseNotesMarkdown = null, // Velopack 0.x δεν επιστρέφει notes εύκολα
                };
            }
            catch (Exception ex)
            {
                AppLog.Warn("Update check failed: {Error}", ex.Message);
                return new UpdateInfoResult { UpdateAvailable = false };
            }
        }

        public async Task<bool> DownloadUpdateAsync(CancellationToken ct = default)
        {
            if (_manager is null || _latestUpdateInfo is null)
            {
                AppLog.Warn("Download update: no pending UpdateInfo (did you run CheckForUpdateAsync first?)");
                return false;
            }

            try
            {
                await _manager.DownloadUpdatesAsync(_latestUpdateInfo).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Update download failed");
                return false;
            }
        }

        public void ApplyAndRestart()
        {
            if (_manager is null || _latestUpdateInfo is null)
            {
                AppLog.Warn("ApplyAndRestart: no update to apply");
                return;
            }

            try
            {
                _manager.ApplyUpdatesAndRestart(_latestUpdateInfo);
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "ApplyUpdatesAndRestart failed");
            }
        }
    }
}
