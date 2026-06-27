'use client';

import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useTranslation } from 'react-i18next';

import { useLocaleFormatters } from '@/app/lib/locale-format';
import { ipcFieldErrorMessage, ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import { documentsError } from '@/app/lib/panel-errors';
import type { DocumentListRow } from '../../../shared/ipc';

const PAGE_SIZE = 25;

export type DocumentsPanelProps = {
  clientId: number | null;
};

export function DocumentsPanel({ clientId }: DocumentsPanelProps) {
  const k = typeof window !== 'undefined' ? window.kronos : undefined;
  const { t } = useTranslation('common');
  const { formatLocalDateTime, formatInteger } = useLocaleFormatters();

  const [clientLabel, setClientLabel] = useState('');
  const [rows, setRows] = useState<DocumentListRow[]>([]);
  const [total, setTotal] = useState(0);
  const [offset, setOffset] = useState(0);
  const [search, setSearch] = useState('');
  const [searchDraft, setSearchDraft] = useState('');
  const [loading, setLoading] = useState(false);
  const [banner, setBanner] = useState<{ kind: 'ok' | 'err'; text: string } | null>(null);

  const [selectedDocId, setSelectedDocId] = useState<number | null>(null);
  const [fileName, setFileName] = useState('');
  const [description, setDescription] = useState('');
  const [importNotes, setImportNotes] = useState('');

  useEffect(() => {
    let cancelled = false;
    async function run() {
      if (clientId == null || !window.kronos) {
        setClientLabel('');
        return;
      }
      const r = await window.kronos.clientsGet({ id: clientId });
      if (cancelled) return;
      if (!r.ok || !r.client) {
        setClientLabel('');
        return;
      }
      setClientLabel(`${r.client.Name} ${t('ui.afmParen', { afm: r.client.AFM })}`);
    }
    void run();
    return () => {
      cancelled = true;
    };
  }, [clientId, t]);

  const fetchList = useCallback(
    async (off: number, query: string) => {
      if (!window.kronos || clientId == null) return;
      setLoading(true);
      try {
        const r = await window.kronos.documentsList({
          clientId,
          search: query.trim(),
          limit: PAGE_SIZE,
          offset: off,
        });
        if (!r.ok) {
          const txt = ipcFieldErrorMessage(
            r.error,
            (c) =>
              c === 'client_not_found'
                ? documentsError('client_not_found', t)
                : c
                  ? documentsError(c, t)
                  : documentsError('invalid', t),
            (key) => String(t(key))
          );
          setBanner({ kind: 'err', text: txt });
          setRows([]);
          setTotal(0);
          return;
        }
        setRows(r.rows);
        setTotal(r.total);
        setOffset(off);
        setSearch(query.trim());
      } catch (e) {
        setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
        setRows([]);
        setTotal(0);
      } finally {
        setLoading(false);
      }
    },
    [clientId, t]
  );

  useEffect(() => {
    if (clientId == null) {
      setRows([]);
      setTotal(0);
      setOffset(0);
      setSearch('');
      setSearchDraft('');
      setSelectedDocId(null);
      setFileName('');
      setDescription('');
      setImportNotes('');
      setBanner(null);
      return;
    }
    setBanner(null);
    setSearch('');
    setSearchDraft('');
    setSelectedDocId(null);
    setFileName('');
    setDescription('');
    void fetchList(0, '');
  }, [clientId, fetchList]);

  async function rowClick(row: DocumentListRow) {
    setSelectedDocId(row.Id);
    setBanner(null);
    if (!window.kronos) return;
    setLoading(true);
    try {
      const r = await window.kronos.documentsGet({ id: row.Id });
      if (!r.ok || !r.document) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (c) => documentsError(c, t),
            (key) => String(t(key))
          ),
        });
        setFileName('');
        setDescription('');
        setSelectedDocId(null);
        return;
      }
      setFileName(r.document.FileName);
      setDescription(r.document.Description ?? '');
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function importFile() {
    if (clientId == null || !window.kronos) return;
    setBanner(null);
    setLoading(true);
    try {
      const notes = importNotes.trim();
      const r = await window.kronos.documentsImport({
        clientId,
        description: notes ? notes : undefined,
      });
      if (!r.ok) {
        if (r.error === 'cancelled') {
          setBanner(null);
        } else {
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (c) => documentsError(c, t),
              (key) => String(t(key))
            ),
          });
        }
        return;
      }
      setBanner({
        kind: 'ok',
        text: t('documents.bannerImported', {
          id:
            typeof r.id === 'number' && Number.isFinite(r.id)
              ? formatInteger(r.id)
              : String(r.id ?? t('ui.dash')),
        }),
      });
      setSelectedDocId(null);
      setFileName('');
      setDescription('');
      setImportNotes('');
      await fetchList(0, search);
      setSearchDraft(search);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function openSelected() {
    if (selectedDocId == null || !window.kronos) return;
    setBanner(null);
    setLoading(true);
    try {
      const r = await window.kronos.documentsOpen({ id: selectedDocId });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (c) => documentsError(c, t),
            (key) => String(t(key))
          ),
        });
        return;
      }
      setBanner({ kind: 'ok', text: t('documents.bannerOpened') });
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function revealSelected() {
    if (selectedDocId == null || !window.kronos) return;
    setBanner(null);
    setLoading(true);
    try {
      const r = await window.kronos.documentsReveal({ id: selectedDocId });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (c) => documentsError(c, t),
            (key) => String(t(key))
          ),
        });
        return;
      }
      setBanner({
        kind: 'ok',
        text: t('documents.bannerReveal'),
      });
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function save(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    if (selectedDocId == null || !window.kronos) return;
    setBanner(null);
    const fn = fileName.trim();
    if (!fn) {
      setBanner({ kind: 'err', text: t('documents.fileNameRequired') });
      return;
    }
    setLoading(true);
    try {
      const descTrim = description.trim();
      const r = await window.kronos.documentsUpdate({
        id: selectedDocId,
        fileName: fn,
        description: descTrim ? descTrim : null,
      });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (c) => documentsError(c, t),
            (key) => String(t(key))
          ),
        });
        return;
      }
      setBanner({ kind: 'ok', text: t('documents.bannerSaved') });
      await fetchList(offset, search);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function deleteSelected() {
    if (selectedDocId == null || !window.kronos) return;
    if (!window.confirm(t('documents.confirmDelete'))) return;
    setLoading(true);
    setBanner(null);
    try {
      const r = await window.kronos.documentsDelete({ id: selectedDocId });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (c) => documentsError(c, t),
            (key) => String(t(key))
          ),
        });
        return;
      }
      setBanner({ kind: 'ok', text: t('documents.bannerDeleted') });
      setSelectedDocId(null);
      setFileName('');
      setDescription('');
      let next = offset;
      if (rows.length <= 1 && offset >= PAGE_SIZE) {
        next = Math.max(0, offset - PAGE_SIZE);
      }
      await fetchList(next, search);
      setSearchDraft(search);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function applySearch(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    const q = searchDraft.trim();
    setSearchDraft(q);
    setBanner(null);
    await fetchList(0, q);
  }

  async function prevPage() {
    await fetchList(Math.max(0, offset - PAGE_SIZE), search);
    setSearchDraft(search);
  }

  async function nextPage() {
    await fetchList(offset + PAGE_SIZE, search);
    setSearchDraft(search);
  }

  const start = total === 0 ? 0 : offset + 1;
  const end = Math.min(offset + rows.length, total);
  const canPrev = offset > 0 && !loading && clientId != null;
  const canNext = clientId != null && offset + rows.length < total && !loading;

  if (!k) {
    return <p className="msg-error">{t('documents.needsElectron')}</p>;
  }

  if (clientId == null) {
    return (
      <section className="card documents-card">
        <h2 style={{ margin: '0 0 0.5rem' }}>{t('documents.title')}</h2>
        <p className="muted">{t('documents.pickClientHint')}</p>
      </section>
    );
  }

  return (
    <section className="card documents-card">
      <div className="clients-toolbar">
        <div>
          <h2 style={{ margin: 0 }}>{t('documents.title')}</h2>
          <p className="muted small" style={{ margin: '0.35rem 0 0' }}>
            {t('documents.clientHeading')} <strong>{clientLabel || `#${formatInteger(clientId)}`}</strong>
          </p>
        </div>
        <div className="clients-toolbar-actions">
          <button
            type="button"
            className="btn-secondary"
            disabled={loading}
            onClick={() => void importFile()}
          >
            {t('documents.importFile')}
          </button>
        </div>
      </div>

      <label className="span-2 muted small" style={{ display: 'block', marginBottom: '0.5rem' }}>
        {t('documents.importNotesLabel')}
        <input
          type="text"
          value={importNotes}
          onChange={(e) => setImportNotes(e.target.value)}
          placeholder={String(t('documents.importNotesPlaceholder'))}
          style={{ marginTop: '0.35rem', width: '100%', maxWidth: '28rem' }}
        />
      </label>

      <form onSubmit={(e) => void applySearch(e)} className="clients-search">
        <input
          type="search"
          value={searchDraft}
          onChange={(e) => setSearchDraft(e.target.value)}
          placeholder={String(t('documents.searchPlaceholder'))}
          aria-label={String(t('documents.searchAria'))}
        />
        <button type="submit" disabled={loading}>
          {t('ui.apply')}
        </button>
      </form>

      <p className="muted small">
        {t('ui.showingRange', {
          start: formatInteger(start),
          end: formatInteger(end),
          total: formatInteger(total),
        })}
        {loading ? ` ${t('ui.loadingSuffix')}` : ''}
      </p>

      {banner?.text ? <p className={banner.kind === 'ok' ? 'msg-info' : 'msg-error'}>{banner.text}</p> : null}

      <div className="table-wrap">
        <table className="data-table">
          <thead>
            <tr>
              <th>{t('documents.tableId')}</th>
              <th>{t('documents.tableName')}</th>
              <th>{t('documents.tableDate')}</th>
              <th>{t('documents.tableDesc')}</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr
                key={row.Id}
                className={row.Id === selectedDocId ? 'row-selected' : undefined}
                tabIndex={0}
                role="button"
                onClick={() => void rowClick(row)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    void rowClick(row);
                  }
                }}
              >
                <td>{formatInteger(row.Id)}</td>
                <td>{row.FileName}</td>
                <td>{row.UploadDate.length >= 8 ? formatLocalDateTime(row.UploadDate) : row.UploadDate}</td>
                <td>
                  {row.Description
                    ? row.Description.length > 48
                      ? `${row.Description.slice(0, 47)}…`
                      : row.Description
                    : t('ui.dash')}
                </td>
              </tr>
            ))}
            {!loading && rows.length === 0 ? (
              <tr>
                <td colSpan={4} className="muted">
                  {t('documents.emptyRows')}
                </td>
              </tr>
            ) : null}
          </tbody>
        </table>
      </div>

      <div className="pager">
        <button type="button" className="btn-secondary" disabled={!canPrev} onClick={() => void prevPage()}>
          {t('ui.previous')}
        </button>
        <button type="button" className="btn-secondary" disabled={!canNext} onClick={() => void nextPage()}>
          {t('ui.next')}
        </button>
      </div>

      <h3 style={{ marginTop: '1.25rem' }}>
        {selectedDocId == null
          ? t('documents.captionPickRow')
          : t('documents.captionNumbered', { id: formatInteger(selectedDocId) })}
      </h3>

      <form onSubmit={(e) => void save(e)} className="form-grid">
        <label className="span-2">
          {t('documents.displayName')}
          <input
            disabled={selectedDocId == null}
            value={fileName}
            onChange={(e) => setFileName(e.target.value)}
          />
        </label>
        <label className="span-2">
          {t('documents.description')}
          <textarea
            rows={3}
            disabled={selectedDocId == null}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </label>

        <div className="form-actions span-2">
          <button type="submit" disabled={loading || selectedDocId == null}>
            {t('documents.saveMetadata')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading || selectedDocId == null}
            onClick={() => void openSelected()}
          >
            {t('documents.openSystem')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading || selectedDocId == null}
            onClick={() => void revealSelected()}
          >
            {t('documents.revealFolder')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading || selectedDocId == null}
            onClick={() => void deleteSelected()}
          >
            {t('ui.delete')}
          </button>
        </div>
      </form>
    </section>
  );
}
