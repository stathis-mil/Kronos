'use client';

import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useTranslation } from 'react-i18next';

import { useLocaleFormatters } from '@/app/lib/locale-format';
import { ipcFieldErrorMessage, ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import type { AuditLogRow } from '../../../shared/ipc';

const PAGE_SIZE = 40;

export function AuditLogsPanel() {
  const k = typeof window !== 'undefined' ? window.kronos : undefined;
  const { t } = useTranslation('common');
  const { formatLocalDateTime, formatInteger } = useLocaleFormatters();
  const [rows, setRows] = useState<AuditLogRow[]>([]);
  const [total, setTotal] = useState(0);
  const [offset, setOffset] = useState(0);
  const [search, setSearch] = useState('');
  const [searchDraft, setSearchDraft] = useState('');
  const [loading, setLoading] = useState(false);
  const [banner, setBanner] = useState<string | null>(null);

  const fetchList = useCallback(
    async (off: number, query: string) => {
      if (!window.kronos) return;
      setLoading(true);
      try {
        const r = await window.kronos.auditLogsList({
          search: query.trim(),
          limit: PAGE_SIZE,
          offset: off,
        });
        if (!r.ok) {
          setBanner(
            ipcFieldErrorMessage(
              r.error,
              (c) => c ?? t('errors.listFailed'),
              (key) => String(t(key))
            )
          );
          setRows([]);
          setTotal(0);
          return;
        }
        setRows(r.rows);
        setTotal(r.total);
        setOffset(off);
        setSearch(query.trim());
        setBanner(null);
      } catch (e) {
        setBanner(ipcThrownUserMessage(e, (key) => String(t(key))));
        setRows([]);
        setTotal(0);
      } finally {
        setLoading(false);
      }
    },
    [t]
  );

  useEffect(() => {
    void fetchList(0, '');
  }, [fetchList]);

  async function applySearch(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    const q = searchDraft.trim();
    setSearchDraft(q);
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
  const canPrev = offset > 0 && !loading;
  const canNext = offset + rows.length < total && !loading;

  if (!k) {
    return null;
  }

  return (
    <section className="card audit-logs-card">
      <details>
        <summary style={{ cursor: 'pointer', fontWeight: 600 }}>{t('audit.summary')}</summary>
        <p className="muted small">{t('audit.intro')}</p>

        <form
          onSubmit={(e) => void applySearch(e)}
          className="clients-search"
          style={{ marginTop: '0.75rem' }}
        >
          <input
            type="search"
            value={searchDraft}
            onChange={(e) => setSearchDraft(e.target.value)}
            placeholder={String(t('audit.searchPlaceholder'))}
            aria-label={String(t('audit.searchAria'))}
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

        {banner ? <p className="msg-error">{banner}</p> : null}

        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                <th>{t('audit.colTime')}</th>
                <th>{t('audit.colUser')}</th>
                <th>{t('audit.colAction')}</th>
                <th>{t('audit.colEntity')}</th>
                <th>{t('audit.colId')}</th>
                <th>{t('audit.colDetails')}</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row.Id}>
                  <td className="small">{formatLocalDateTime(row.Timestamp)}</td>
                  <td>{row.Username}</td>
                  <td>{row.Action}</td>
                  <td>{row.EntityType}</td>
                  <td>{row.EntityId != null ? formatInteger(row.EntityId) : t('ui.dash')}</td>
                  <td className="small prewrap" style={{ maxWidth: '18rem' }}>
                    {row.Details
                      ? row.Details.length > 120
                        ? `${row.Details.slice(0, 119)}…`
                        : row.Details
                      : t('ui.dash')}
                  </td>
                </tr>
              ))}
              {!loading && rows.length === 0 ? (
                <tr>
                  <td colSpan={6} className="muted">
                    {t('audit.emptyRows')}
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
      </details>
    </section>
  );
}
