'use client';

import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { ipcFieldErrorMessage, ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import { fullBackupError, peekBackupError } from '@/app/lib/panel-errors';
import { useLocaleFormatters } from '@/app/lib/locale-format';

import type { FullBackupPeekSummary } from '../../../shared/ipc';

function PeekDetails({ s }: { s: FullBackupPeekSummary }) {
  const { t } = useTranslation('common');
  const { formatApproxBytesIEC, formatInteger } = useLocaleFormatters();

  const rc = s.rowCounts;

  function sqliteLbl(): string {
    if (!s.dbPresent) return String(t('ui.dash'));
    if (s.sqliteHeaderLooksValid === true) return String(t('backup.peek.sqliteOk'));
    if (s.sqliteHeaderLooksValid === false) return String(t('backup.peek.sqliteBad'));
    return String(t('backup.peek.sqliteUnchecked'));
  }

  const dash = String(t('ui.dash'));

  const countsLine =
    rc && [rc.users, rc.clients, rc.obligations, rc.documents].some((v) => typeof v === 'number')
      ? String(
          t('backup.peek.countsLine', {
            users: typeof rc.users === 'number' ? formatInteger(rc.users) : dash,
            clients: typeof rc.clients === 'number' ? formatInteger(rc.clients) : dash,
            obligations: typeof rc.obligations === 'number' ? formatInteger(rc.obligations) : dash,
            documents: typeof rc.documents === 'number' ? formatInteger(rc.documents) : dash,
          })
        )
      : null;

  const dbSize =
    s.dbPresent && typeof s.dbApproxUncompressedBytes === 'number'
      ? formatApproxBytesIEC(s.dbApproxUncompressedBytes)
      : null;

  const metaLine =
    (s.metadataPresent ? String(t('backup.peek.metaOkRead')) : String(t('backup.peek.metaMissing'))) +
    (s.format
      ? String(
          s.backupMetadataVersion != null
            ? t('backup.peek.metaFormatFmt', {
                format: s.format,
                version: String(s.backupMetadataVersion),
              })
            : t('backup.peek.metaFormatOnly', { format: s.format })
        )
      : '');

  const appHostPieces = [
    s.appVersion ? String(t('backup.peek.versionLbl', { v: s.appVersion })) : null,
    s.hostHostname ? String(t('backup.peek.hostLbl', { h: s.hostHostname })) : null,
  ].filter(Boolean);
  const appHostLine =
    appHostPieces.length === 0
      ? dash
      : String(t('backup.peek.appParts', { parts: appHostPieces.join(' · ') }));

  const dbRow = s.dbPresent
    ? `${s.dbCandidateName ?? '?'}${dbSize ? String(t('backup.peek.approxUncompressedSuffix', { size: dbSize })) : ''}`
    : String(t('backup.peek.notFoundDb'));

  return (
    <div className="backup-peek muted small" style={{ marginTop: '0.75rem' }}>
      <p style={{ marginBottom: '0.35rem' }}>
        <strong>{String(t('backup.peek.file'))}:</strong> {s.pickedPath}
      </p>
      <ul style={{ margin: 0, paddingLeft: '1.2rem' }}>
        <li>
          <strong>{String(t('backup.peek.dbInZip'))}:</strong> {dbRow}
        </li>
        <li>
          <strong>{String(t('backup.peek.sqliteHeader'))}:</strong> {sqliteLbl()}
        </li>
        <li>
          <strong>{String(t('backup.peek.metaJson'))}:</strong> {metaLine}
        </li>
        {s.exportedAt ? (
          <li>
            <strong>{String(t('backup.peek.metaExportedAt'))}:</strong> {s.exportedAt}
          </li>
        ) : null}
        {(s.appVersion || s.hostHostname) && (
          <li>
            <strong>{String(t('backup.peek.appHost'))}:</strong> {appHostLine}
          </li>
        )}
        {typeof s.migrationsRecorded === 'number' ? (
          <li>
            <strong>{String(t('backup.peek.migrationsRecorded'))}:</strong>{' '}
            {formatInteger(s.migrationsRecorded)}
          </li>
        ) : null}
        {countsLine ? (
          <li>
            <strong>{String(t('backup.peek.rowCountsMeta'))}:</strong> {countsLine}
          </li>
        ) : null}
        <li>
          {String(
            t('backup.peek.documentsZipLine', {
              entries: formatInteger(s.documentZipEntriesCount),
              approx: formatApproxBytesIEC(s.documentsApproxUncompressedBytes),
            })
          )}
        </li>
      </ul>
      <p className="muted small" style={{ marginTop: '0.5rem', marginBottom: 0 }}>
        {String(t('backup.peek.footerZipNote'))}
      </p>
    </div>
  );
}

export function BackupPanel() {
  const k = typeof window !== 'undefined' ? window.kronos : undefined;
  const { t } = useTranslation('common');
  const [loading, setLoading] = useState(false);
  const [banner, setBanner] = useState<{ kind: 'ok' | 'err'; text: string } | null>(null);
  const [peek, setPeek] = useState<FullBackupPeekSummary | null>(null);

  async function exportZip() {
    if (!window.kronos) return;
    setBanner(null);
    setLoading(true);
    try {
      const r = await window.kronos.backupFullExport();
      if (!r.ok) {
        if (r.error !== 'cancelled')
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (code) => fullBackupError(code, t),
              (key) => String(t(key))
            ),
          });
        return;
      }
      setBanner({
        kind: 'ok',
        text: r.savedPath
          ? String(t('backup.bannerExportPath', { path: r.savedPath }))
          : String(t('backup.bannerExportDone')),
      });
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function peekZip() {
    if (!window.kronos) return;
    setBanner(null);
    setPeek(null);
    setLoading(true);
    try {
      const r = await window.kronos.backupFullPeek();
      if (!r.ok) {
        if (r.error !== 'cancelled')
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (code) => peekBackupError(code, t),
              (key) => String(t(key))
            ),
          });
        return;
      }
      if (r.summary) setPeek(r.summary);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function importZip() {
    if (!window.kronos) return;
    if (!window.confirm(String(t('backup.confirmRestore')))) {
      return;
    }
    setBanner(null);
    setLoading(true);
    try {
      const r = await window.kronos.backupFullImport();
      if (!r.ok) {
        if (r.error !== 'cancelled')
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (code) => fullBackupError(code, t),
              (key) => String(t(key))
            ),
          });
      }
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  if (!k) return <p className="msg-error">{String(t('backup.needsElectron'))}</p>;

  return (
    <section className="card">
      <h2>{String(t('backup.title'))}</h2>
      <p className="muted small">{String(t('backup.intro'))}</p>
      <div style={{ display: 'flex', flexWrap: 'wrap', gap: '0.5rem', marginTop: '0.75rem' }}>
        <button type="button" className="btn-secondary" disabled={loading} onClick={() => void exportZip()}>
          {String(t('backup.exportZip'))}
        </button>
        <button type="button" className="btn-secondary" disabled={loading} onClick={() => void peekZip()}>
          {String(t('backup.peekZip'))}
        </button>
        <button type="button" className="btn-secondary" disabled={loading} onClick={() => void importZip()}>
          {String(t('backup.importZip'))}
        </button>
      </div>
      {loading ? <p className="muted small">{String(t('ui.processing'))}</p> : null}
      {peek ? <PeekDetails s={peek} /> : null}
      {banner ? <p className={banner.kind === 'ok' ? 'msg-info' : 'msg-error'}>{banner.text}</p> : null}
    </section>
  );
}
