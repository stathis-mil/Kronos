'use client';

import { ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import type { UpdatesAvailableHintPayload, UpdatesDownloadProgressPayload } from '../../../shared/ipc';
import {
  parseUpdatesCheckResult,
  parseUpdatesDownloadResult,
  parseUpdatesGetStatusResult,
  parseUpdatesQuitInstallResult,
} from '../../../shared/updates-ipc-parse';
import { ReactNode, useCallback, useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';

type BridgeMode = 'unknown' | 'ready' | 'inactive_packaged' | 'missing';

/** Φάση ροής στην UI (/renderer). */
type UiPhase =
  | 'idle'
  | 'checking'
  | 'up_to_date'
  | 'available'
  | 'downloading'
  | 'downloaded_ready'
  | 'inactive'
  | 'unsupported_here'
  | 'error';

export default function UpdatesControls(): ReactNode {
  const { t } = useTranslation('common');

  const ipcT = useCallback((key: string) => String(t(key)), [t]);

  const [bridgeMode, setBridgeMode] = useState<BridgeMode>('unknown');

  const [phase, setPhase] = useState<UiPhase>('idle');
  /** Έκδοση από `app.getVersion()` (πριν από έλεγχο updater). */
  const [installedAppVersion, setInstalledAppVersion] = useState<string | undefined>(
    undefined
  );
  const [currentVersion, setCurrentVersion] = useState<string | undefined>(undefined);
  const [pending, setPending] = useState<{
    latestVersion: string;
    releaseNotesSnippet?: string;
  } | null>(null);

  const [banner, setBanner] = useState<string | undefined>(undefined);
  const [downloadPct, setDownloadPct] = useState<number | undefined>(undefined);

  const applyAvailableHint = useCallback((hint: UpdatesAvailableHintPayload): void => {
    setPhase('available');
    setCurrentVersion(hint.currentVersion);
    setPending({
      latestVersion: hint.latestVersion,
      releaseNotesSnippet:
        typeof hint.releaseNotesSnippet === 'string' ? hint.releaseNotesSnippet : undefined,
    });
    setBanner(undefined);
    setDownloadPct(undefined);
  }, []);

  useEffect(() => {
    const k = typeof window !== 'undefined' && window.kronos ? window.kronos : undefined;
    if (
      !k?.updatesCheck ||
      !k?.updatesDownload ||
      !k?.updatesQuitInstall ||
      !k?.onUpdatesDownloadProgress
    ) {
      setBridgeMode('missing');
      setPhase('unsupported_here');
      return;
    }

    const offProgress = k.onUpdatesDownloadProgress((payload: UpdatesDownloadProgressPayload) => {
      const p =
        typeof payload.percent === 'number'
          ? Math.round(Math.min(100, Math.max(0, payload.percent)))
          : undefined;
      setDownloadPct(p);
    });

    const offHint = k.onUpdatesAvailableHint
      ? k.onUpdatesAvailableHint((hint) => {
          applyAvailableHint(hint);
        })
      : (): void => {};

    let cancelled = false;

    void (async (): Promise<void> => {
      if (k.updatesGetStatus) {
        try {
          const statusRaw = await k.updatesGetStatus();
          const status = parseUpdatesGetStatusResult(statusRaw);
          if (cancelled) return;
          if (status) {
            setInstalledAppVersion(status.currentVersion);
            if (!status.supported) {
              setBridgeMode('missing');
              setPhase('unsupported_here');
              return;
            }
            if (!status.active) {
              setBridgeMode('inactive_packaged');
              setPhase('inactive');
              return;
            }
          }
        } catch {
          if (cancelled) return;
        }
      }

      if (cancelled) return;
      setBridgeMode('ready');
      setPhase('idle');

      if (!k.updatesGetStatus && k.getVersion) {
        void k.getVersion().then((v) => {
          const trimmed = typeof v === 'string' ? v.trim() : '';
          if (trimmed) setInstalledAppVersion(trimmed);
        });
      }
    })();

    return (): void => {
      cancelled = true;
      offProgress();
      offHint();
    };
  }, [applyAvailableHint]);

  const clearSoftState = useCallback((): void => {
    setPending(null);
    setBanner(undefined);
    setDownloadPct(undefined);
    setCurrentVersion(undefined);
    if (bridgeMode === 'ready') setPhase('idle');
  }, [bridgeMode]);

  const runCheck = useCallback(async (): Promise<void> => {
    const k = typeof window !== 'undefined' ? window.kronos : undefined;
    if (!k?.updatesCheck) {
      setBridgeMode('missing');
      setPhase('unsupported_here');
      setBanner(undefined);
      return;
    }

    setPhase('checking');
    setBanner(undefined);
    setPending(null);
    setDownloadPct(undefined);

    try {
      const raw = await k.updatesCheck();
      const parsed = parseUpdatesCheckResult(raw);
      if (!parsed) {
        setPhase('error');
        setBanner(t('updates.checkUnexpected'));
        return;
      }

      if (parsed.ok === true && parsed.variant === 'up_to_date') {
        setPhase('up_to_date');
        setCurrentVersion(parsed.currentVersion);
        setPending(null);
        setBanner(undefined);
        return;
      }

      if (parsed.ok === true && parsed.variant === 'available') {
        setPhase('available');
        setCurrentVersion(parsed.currentVersion);
        setPending({
          latestVersion: parsed.latestVersion,
          releaseNotesSnippet:
            typeof parsed.releaseNotesSnippet === 'string' ? parsed.releaseNotesSnippet : undefined,
        });
        setBanner(undefined);
        return;
      }

      if (parsed.ok === false && parsed.reason === 'unsupported') {
        setPhase('unsupported_here');
        setBanner(parsed.message ?? t('updates.unsupported'));
        return;
      }

      if (parsed.ok === false && parsed.reason === 'inactive') {
        setPhase('inactive');
        setBanner(parsed.message ?? t('updates.inactive'));
        return;
      }

      setPhase('error');
      const detail =
        typeof parsed.message === 'string'
          ? t('updates.checkFailedDetail', { message: parsed.message })
          : t('updates.checkFailed');
      setBanner(detail);
    } catch (e: unknown) {
      setPhase('error');
      setBanner(ipcThrownUserMessage(e, ipcT));
    }
  }, [ipcT, t]);

  const runDownload = useCallback(async (): Promise<void> => {
    const k = typeof window !== 'undefined' ? window.kronos : undefined;
    if (!k?.updatesDownload) return;

    if (!pending) {
      setBanner(t('updates.noUpdateInfo'));
      return;
    }

    setPhase('downloading');
    setBanner(undefined);
    setDownloadPct(undefined);

    try {
      const raw = await k.updatesDownload();
      const parsed = parseUpdatesDownloadResult(raw);
      if (!parsed) {
        setPhase('available');
        setBanner(t('updates.downloadUnexpected'));
        return;
      }

      if (parsed.ok === true) {
        setPhase('downloaded_ready');
        setBanner(undefined);
        return;
      }

      if (parsed.reason === 'unsupported') {
        setPhase('unsupported_here');
        setBanner(parsed.message ?? t('updates.unsupported'));
        return;
      }

      if (parsed.reason === 'inactive') {
        setPhase('inactive');
        setBanner(parsed.message ?? t('updates.inactive'));
        return;
      }

      if (parsed.reason === 'no_update_info') {
        setPhase(pending ? 'available' : 'idle');
        setBanner(t('updates.noUpdateInfo'));
        return;
      }

      const msg =
        typeof parsed.message === 'string'
          ? `${t('updates.downloadFailed')} ${parsed.message}`
          : t('updates.downloadFailed');
      setPhase('available');
      setBanner(msg);
    } catch (e: unknown) {
      setPhase('available');
      setBanner(`${t('updates.downloadFailed')} ${ipcThrownUserMessage(e, ipcT)}`);
    }
  }, [ipcT, pending, t]);

  const runQuitInstall = useCallback(async (): Promise<void> => {
    const k = typeof window !== 'undefined' ? window.kronos : undefined;
    if (!k?.updatesQuitInstall) return;

    setBanner(undefined);

    try {
      const raw = await k.updatesQuitInstall();
      const parsed = parseUpdatesQuitInstallResult(raw);

      if (parsed?.ok === true) {
        return;
      }

      if (parsed?.ok === false) {
        const base =
          parsed.reason === 'unsupported' ? t('updates.unsupported') : t('updates.quitInstallFailed');
        setBanner(parsed.message ?? base);
      } else {
        setBanner(t('updates.quitInstallUnexpected'));
      }
    } catch (e: unknown) {
      setBanner(ipcThrownUserMessage(e, ipcT));
    }
  }, [ipcT, t]);

  const notesNode = useMemo((): ReactNode => {
    const note = pending?.releaseNotesSnippet;
    if (!note || !note.trim()) return null;
    return (
      <details className="updates-notes muted small">
        <summary>{t('updates.notes')}</summary>
        <pre className="updates-notes-pre">{note.trim()}</pre>
      </details>
    );
  }, [pending?.releaseNotesSnippet, t]);

  if (bridgeMode === 'unknown') {
    return <div className="updates-controls" aria-hidden />;
  }

  if (bridgeMode === 'missing') {
    return (
      <div className="updates-controls muted small" aria-live="polite">
        {t('updates.unsupported')}
      </div>
    );
  }

  if (bridgeMode === 'inactive_packaged') {
    return (
      <div className="updates-controls muted small" aria-live="polite">
        {installedAppVersion !== undefined ? (
          <span>{t('updates.installedLabel', { version: installedAppVersion })} · </span>
        ) : null}
        {t('updates.inactive')}
      </div>
    );
  }

  return (
    <div
      className={`updates-controls${phase === 'available' ? ' updates-controls--available' : ''}`}
      aria-live="polite"
    >
      <div className="updates-controls-row">
        <button
          type="button"
          className="btn-secondary"
          disabled={phase === 'checking'}
          onClick={() => void runCheck()}
        >
          {phase === 'checking' ? t('updates.checking') : t('updates.check')}
        </button>

        <button
          type="button"
          className="btn-secondary"
          disabled={phase !== 'available'}
          onClick={() => void runDownload()}
        >
          {phase === 'downloading' ? t('updates.downloading') : t('updates.download')}
        </button>

        <button
          type="button"
          className="btn-secondary"
          disabled={phase !== 'downloaded_ready'}
          onClick={() => void runQuitInstall()}
        >
          {t('updates.installRestart')}
        </button>

        <button type="button" className="btn-link small" onClick={clearSoftState}>
          {t('updates.reset')}
        </button>

        {phase === 'idle' && installedAppVersion !== undefined ? (
          <span className="muted small">{t('updates.installedLabel', { version: installedAppVersion })}</span>
        ) : null}

        {phase === 'downloading' && typeof downloadPct === 'number' ? (
          <>
            <span className="updates-progress-meter" aria-label={t('updates.progressAria')}>
              <span className="updates-progress-fill" style={{ width: `${downloadPct}%` }} />
            </span>
            <span className="muted small">{t('updates.progress', { percent: downloadPct })}</span>
          </>
        ) : null}
      </div>

      {phase === 'up_to_date' && currentVersion !== undefined ? (
        <p className="muted small updates-status">{t('updates.upToDate', { version: currentVersion })}</p>
      ) : null}

      {phase === 'available' && pending !== null && currentVersion !== undefined ? (
        <p className="muted small updates-status">
          {t('updates.available', {
            latest: pending.latestVersion,
            current: currentVersion,
          })}
        </p>
      ) : null}

      {phase === 'downloaded_ready' ? (
        <p className="muted small updates-status">{t('updates.downloadDone')}</p>
      ) : null}

      {banner ? (
        <p className={`muted small updates-status prewrap${phase === 'error' ? ' msg-error' : ''}`}>
          {banner}
        </p>
      ) : null}

      {pending && phase === 'available' ? notesNode : null}
    </div>
  );
}
