'use client';

import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useTranslation } from 'react-i18next';

import { useLocaleFormatters } from '@/app/lib/locale-format';
import { ipcFieldErrorMessage, ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import { obligationCategoryLabel, obligationStatusLabel } from '@/app/lib/obligations-display';
import { obligationsError } from '@/app/lib/panel-errors';
import type { ObligationListItem, ObligationSavePayload } from '../../../shared/ipc';

const PAGE_SIZE = 30;

function todayISO(): string {
  return new Date().toISOString().slice(0, 10);
}

export type ObligationsPanelProps = {
  /** Πελάτης των υποχρεώσεων (από τον πίνακα πελατών). */
  clientId: number | null;
};

export function ObligationsPanel({ clientId }: ObligationsPanelProps) {
  const k = typeof window !== 'undefined' ? window.kronos : undefined;
  const { t } = useTranslation('common');
  const { formatCalendarDate, formatInteger } = useLocaleFormatters();

  const makeEmpty = useCallback(
    (): ObligationSavePayload => ({
      Title: '',
      Category: 'Άλλο',
      DueDate: todayISO(),
      Status: 'pending',
      Notes: '',
    }),
    []
  );

  const [clientLabel, setClientLabel] = useState('');
  const [rows, setRows] = useState<ObligationListItem[]>([]);
  const [total, setTotal] = useState(0);
  const [offset, setOffset] = useState(0);
  const [search, setSearch] = useState('');
  const [searchDraft, setSearchDraft] = useState('');
  const [loading, setLoading] = useState(false);
  const [banner, setBanner] = useState<{ kind: 'ok' | 'err'; text: string } | null>(null);

  const [selectedObsId, setSelectedObsId] = useState<number | null>(null);
  const [form, setForm] = useState<ObligationSavePayload>(() => ({
    Title: '',
    Category: 'Άλλο',
    DueDate: todayISO(),
    Status: 'pending',
    Notes: '',
  }));

  /** Επικεφαλίδα πελάτη */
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
        const r = await window.kronos.obligationsList({
          clientId,
          search: query.trim(),
          limit: PAGE_SIZE,
          offset: off,
        });
        if (!r.ok) {
          const txt =
            r.error === 'client_not_found'
              ? obligationsError('client_not_found', t)
              : ipcFieldErrorMessage(
                  r.error,
                  (c) => obligationsError(c ?? 'invalid', t),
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
      setSelectedObsId(null);
      setForm(makeEmpty());
      setBanner(null);
      return;
    }
    setBanner(null);
    setSearch('');
    setSearchDraft('');
    setSelectedObsId(null);
    setForm(makeEmpty());
    void fetchList(0, '');
  }, [clientId, fetchList, makeEmpty]);

  function newObligation() {
    setSelectedObsId(null);
    setForm(makeEmpty());
    setBanner({ kind: 'ok', text: t('obligations.bannerNew') });
  }

  async function rowClick(row: ObligationListItem) {
    setSelectedObsId(row.Id);
    setBanner(null);
    if (!window.kronos) return;
    setLoading(true);
    try {
      const r = await window.kronos.obligationsGet({ id: row.Id });
      if (!r.ok || !r.obligation) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (code) => obligationsError(code, t),
            (key) => String(t(key))
          ),
        });
        setForm(makeEmpty());
        setSelectedObsId(null);
        return;
      }
      const ob = r.obligation;
      setForm({
        Title: ob.Title,
        Category: ob.Category,
        DueDate: ob.DueDate.length >= 10 ? ob.DueDate.slice(0, 10) : ob.DueDate,
        Status: ob.Status,
        Notes: ob.Notes ?? '',
      });
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function save(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    if (clientId == null || !window.kronos) return;
    setBanner(null);
    if (!form.Title.trim() || !form.DueDate.trim()) {
      setBanner({ kind: 'err', text: t('obligations.titleDueRequired') });
      return;
    }
    setLoading(true);
    try {
      if (selectedObsId == null) {
        const r = await window.kronos.obligationsCreate({ ...form, clientId });
        if (!r.ok) {
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (code) => obligationsError(code, t),
              (key) => String(t(key))
            ),
          });
          return;
        }
        setBanner({
          kind: 'ok',
          text: t('obligations.bannerSaved', {
            id:
              typeof r.id === 'number' && Number.isFinite(r.id)
                ? formatInteger(r.id)
                : String(r.id ?? t('ui.dash')),
          }),
        });
        setSelectedObsId(null);
        setForm(makeEmpty());
        await fetchList(0, search);
        setSearchDraft(search);
        return;
      }
      const r = await window.kronos.obligationsUpdate({ id: selectedObsId, ...form });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (code) => obligationsError(code, t),
            (key) => String(t(key))
          ),
        });
        return;
      }
      setBanner({ kind: 'ok', text: t('obligations.bannerUpdated') });
      await fetchList(offset, search);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function deleteSelected() {
    if (selectedObsId == null || !window.kronos) return;
    if (!window.confirm(t('obligations.confirmDelete'))) return;
    setLoading(true);
    setBanner(null);
    try {
      const r = await window.kronos.obligationsDelete({ id: selectedObsId });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (code) => obligationsError(code, t),
            (key) => String(t(key))
          ),
        });
        return;
      }
      setBanner({ kind: 'ok', text: t('obligations.bannerDeleted') });
      setSelectedObsId(null);
      setForm(makeEmpty());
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
    return <p className="msg-error">{t('obligations.needsElectron')}</p>;
  }

  if (clientId == null) {
    return (
      <section className="card obligations-card">
        <h2 style={{ margin: '0 0 0.5rem' }}>{t('obligations.title')}</h2>
        <p className="muted">{t('obligations.pickClientHint')}</p>
      </section>
    );
  }

  return (
    <section className="card obligations-card">
      <div className="clients-toolbar">
        <div>
          <h2 style={{ margin: 0 }}>{t('obligations.title')}</h2>
          <p className="muted small" style={{ margin: '0.35rem 0 0' }}>
            {t('obligations.clientHeading')} <strong>{clientLabel || `#${formatInteger(clientId)}`}</strong>
          </p>
        </div>
        <div className="clients-toolbar-actions">
          <button type="button" className="btn-secondary" onClick={() => void newObligation()}>
            {t('obligations.newObligation')}
          </button>
        </div>
      </div>

      <form onSubmit={(e) => void applySearch(e)} className="clients-search">
        <input
          type="search"
          value={searchDraft}
          onChange={(e) => setSearchDraft(e.target.value)}
          placeholder={String(t('obligations.searchPlaceholder'))}
          aria-label={String(t('obligations.searchAria'))}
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

      {banner ? <p className={banner.kind === 'ok' ? 'msg-info' : 'msg-error'}>{banner.text}</p> : null}

      <div className="table-wrap">
        <table className="data-table">
          <thead>
            <tr>
              <th>{t('obligations.tableId')}</th>
              <th>{t('obligations.tableTitle')}</th>
              <th>{t('obligations.tableCategory')}</th>
              <th>{t('obligations.tableDue')}</th>
              <th>{t('obligations.tableStatus')}</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr
                key={row.Id}
                className={row.Id === selectedObsId ? 'row-selected' : undefined}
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
                <td>{row.Title}</td>
                <td>{obligationCategoryLabel(row.Category, t)}</td>
                <td>{formatCalendarDate(row.DueDate)}</td>
                <td>{obligationStatusLabel(row.Status, t)}</td>
              </tr>
            ))}
            {!loading && rows.length === 0 ? (
              <tr>
                <td colSpan={5} className="muted">
                  {t('obligations.emptyRows')}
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
        {selectedObsId == null
          ? t('obligations.captionNewOrPick')
          : t('obligations.captionEditNumbered', { id: formatInteger(selectedObsId) })}
      </h3>

      <form onSubmit={(e) => void save(e)} className="form-grid">
        <label className="span-2">
          {t('obligations.titleStar')}
          <input
            required
            value={form.Title}
            onChange={(e) => setForm((s) => ({ ...s, Title: e.target.value }))}
          />
        </label>
        <label>
          {t('obligations.category')}
          <input
            list="ob-categories"
            value={form.Category}
            onChange={(e) => setForm((s) => ({ ...s, Category: e.target.value }))}
          />
          <datalist id="ob-categories">
            <option value="ΦΠΑ">{String(t('obligations.cats.vat'))}</option>
            <option value="Μισθοδοσία">{String(t('obligations.cats.payroll'))}</option>
            <option value="ΕΝΦΙΑ">{String(t('obligations.cats.enfia'))}</option>
            <option value="Φόρος εισοδήματος">{String(t('obligations.cats.income_tax'))}</option>
            <option value="ΕΦΚΑ / Ασφαλιστικά">{String(t('obligations.cats.insurance'))}</option>
            <option value="Άλλο">{String(t('obligations.cats.other'))}</option>
          </datalist>
        </label>
        <label>
          {t('obligations.dueDateStar')}
          <input
            required
            type="date"
            value={form.DueDate.length >= 10 ? form.DueDate.slice(0, 10) : form.DueDate}
            onChange={(e) => setForm((s) => ({ ...s, DueDate: e.target.value }))}
          />
        </label>
        <label>
          {t('obligations.statusLabel')}
          <select value={form.Status} onChange={(e) => setForm((s) => ({ ...s, Status: e.target.value }))}>
            <option value="pending">{t('obligations.status.pending')}</option>
            <option value="done">{t('obligations.status.done')}</option>
            <option value="overdue">{t('obligations.status.overdue')}</option>
            <option value="cancelled">{t('obligations.status.cancelled')}</option>
          </select>
        </label>
        <label className="span-2">
          {t('obligations.notes')}
          <textarea
            rows={3}
            value={form.Notes}
            onChange={(e) => setForm((s) => ({ ...s, Notes: e.target.value }))}
          />
        </label>

        <div className="form-actions">
          <button type="submit" disabled={loading}>
            {t('ui.save')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading || selectedObsId == null}
            onClick={() => void deleteSelected()}
          >
            {t('ui.delete')}
          </button>
        </div>
      </form>
    </section>
  );
}
