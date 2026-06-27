import type {
  UpdatesCheckResult,
  UpdatesDownloadResult,
  UpdatesGetStatusResult,
  UpdatesQuitInstallResult,
} from './ipc';

function isRecord(x: unknown): x is Record<string, unknown> {
  return typeof x === 'object' && x !== null;
}

/** Ασφαλής απόρριψη αν το preload επιστρέψει απροσδόκητο σχήμα. */
export function parseUpdatesCheckResult(raw: unknown): UpdatesCheckResult | null {
  if (!isRecord(raw)) return null;
  if (raw.ok === true && raw.variant === 'up_to_date') {
    if (typeof raw.currentVersion !== 'string') return null;
    if (!('remoteVersion' in raw)) return null;
    const rv = raw.remoteVersion;
    return {
      ok: true,
      variant: 'up_to_date',
      currentVersion: raw.currentVersion,
      remoteVersion:
        rv === null || rv === undefined ? null : typeof rv === 'string' ? rv : null,
    };
  }
  if (raw.ok === true && raw.variant === 'available') {
    if (typeof raw.currentVersion !== 'string' || typeof raw.latestVersion !== 'string')
      return null;
    const note = raw.releaseNotesSnippet;
    return {
      ok: true,
      variant: 'available',
      currentVersion: raw.currentVersion,
      latestVersion: raw.latestVersion,
      ...(typeof note === 'string' ? { releaseNotesSnippet: note } : {}),
    };
  }
  if (raw.ok === false) {
    const r = raw.reason;
    if (r !== 'unsupported' && r !== 'inactive' && r !== 'check_failed') {
      return null;
    }
    const msg = raw.message;
    return {
      ok: false,
      reason: r,
      ...(typeof msg === 'string' ? { message: msg } : {}),
    };
  }
  return null;
}

export function parseUpdatesDownloadResult(raw: unknown): UpdatesDownloadResult | null {
  if (!isRecord(raw)) return null;
  if (raw.ok === true) return { ok: true };
  if (raw.ok === false) {
    const r = raw.reason;
    if (
      r !== 'unsupported' &&
      r !== 'inactive' &&
      r !== 'no_update_info' &&
      r !== 'download_failed'
    ) {
      return null;
    }
    const msg = raw.message;
    return {
      ok: false,
      reason: r,
      ...(typeof msg === 'string' ? { message: msg } : {}),
    };
  }
  return null;
}

export function parseUpdatesQuitInstallResult(raw: unknown): UpdatesQuitInstallResult | null {
  if (!isRecord(raw)) return null;
  if (raw.ok === true) return { ok: true };
  if (raw.ok === false) {
    const r = raw.reason;
    if (r !== 'unsupported' && r !== 'failed') return null;
    const msg = raw.message;
    return {
      ok: false,
      reason: r,
      ...(typeof msg === 'string' ? { message: msg } : {}),
    };
  }
  return null;
}

export function parseUpdatesGetStatusResult(raw: unknown): UpdatesGetStatusResult | null {
  if (!isRecord(raw)) return null;
  if (typeof raw.supported !== 'boolean' || typeof raw.active !== 'boolean') return null;
  if (typeof raw.currentVersion !== 'string' || !raw.currentVersion.trim()) return null;
  return {
    supported: raw.supported,
    active: raw.active,
    currentVersion: raw.currentVersion.trim(),
  };
}
