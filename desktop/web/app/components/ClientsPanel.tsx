'use client';

import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useTranslation } from 'react-i18next';

import { useLocaleFormatters } from '@/app/lib/locale-format';
import { ipcFieldErrorMessage, ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import {
  clientsExportSnapshotError,
  clientsExportZipError,
  clientsImportError,
  clientsMutationError,
} from '@/app/lib/panel-errors';
import type {
  ClientEntity,
  ClientListItem,
  ClientSavePayload,
  ClientImportResult,
  TaxSqlFolderImportProgressPhase,
} from '../../../shared/ipc';

const PAGE_SIZE = 25;

const EMPTY_SAVE: ClientSavePayload = {
  Name: '',
  AFM: '',
  Email: '',
  Phone: '',
  Phone2: '',
  Cellphone: '',
  JobAddress: '',
  JobCity: '',
  JobPostcode: '',
  HomeAddress: '',
  HomeCity: '',
  HomePostcode: '',
  Address: '',
  DOY: '',
  Job: '',
  AMKA: '',
  IBAN: '',
  Bank: '',
  Notes: '',
  TaxisUsername: '',
  TaxisPassword: '',
  IntrastatUsername: '',
  IntrastatPassword: '',
  EstateUsername: '',
  EstatePassword: '',
  OAEEUsername: '',
  OAEEPassword: '',
  OAEDUsername: '',
  OAEDPassword: '',
  GEMHUsername: '',
  GEMHPassword: '',
  CloudUsername: '',
  KEAOUsername: '',
  KEAOPassword: '',
};

function entityToForm(c: ClientEntity): ClientSavePayload {
  return {
    Name: c.Name,
    AFM: c.AFM,
    Email: c.Email ?? '',
    Phone: c.Phone ?? '',
    Phone2: c.Phone2 ?? '',
    Cellphone: c.Cellphone ?? '',
    JobAddress: c.JobAddress ?? '',
    JobCity: c.JobCity ?? '',
    JobPostcode: c.JobPostcode ?? '',
    HomeAddress: c.HomeAddress ?? '',
    HomeCity: c.HomeCity ?? '',
    HomePostcode: c.HomePostcode ?? '',
    Address: c.Address ?? '',
    DOY: c.DOY ?? '',
    Job: c.Job ?? '',
    AMKA: c.AMKA ?? '',
    IBAN: c.IBAN ?? '',
    Bank: c.Bank ?? '',
    Notes: c.Notes ?? '',
    TaxisUsername: c.TaxisUsername ?? '',
    TaxisPassword: c.TaxisPassword ?? '',
    IntrastatUsername: c.IntrastatUsername ?? '',
    IntrastatPassword: c.IntrastatPassword ?? '',
    EstateUsername: c.EstateUsername ?? '',
    EstatePassword: c.EstatePassword ?? '',
    OAEEUsername: c.OAEEUsername ?? '',
    OAEEPassword: c.OAEEPassword ?? '',
    OAEDUsername: c.OAEDUsername ?? '',
    OAEDPassword: c.OAEDPassword ?? '',
    GEMHUsername: c.GEMHUsername ?? '',
    GEMHPassword: c.GEMHPassword ?? '',
    CloudUsername: c.CloudUsername ?? '',
    KEAOUsername: c.KEAOUsername ?? '',
    KEAOPassword: c.KEAOPassword ?? '',
  };
}

export type ClientsPanelProps = {
  /** Ο πελάτης με εστίαση (για υποχρεώσεις / άλλα panels). */
  onClientFocus?: (clientId: number | null) => void;
};

export function ClientsPanel({ onClientFocus }: ClientsPanelProps) {
  const k = typeof window !== 'undefined' ? window.kronos : undefined;
  const { t } = useTranslation('common');
  const { formatInteger } = useLocaleFormatters();

  const [rows, setRows] = useState<ClientListItem[]>([]);
  const [total, setTotal] = useState(0);
  const [offset, setOffset] = useState(0);
  const [search, setSearch] = useState('');
  const [searchDraft, setSearchDraft] = useState('');
  const [loading, setLoading] = useState(false);
  const [banner, setBanner] = useState<{ kind: 'ok' | 'err'; text: string } | null>(null);
  /** Προσωρινή εμφάνιση κωδικών πυλών ως κανονικό κείμενο (αντιγραφή / επικόλληση). */
  const [showPortalPasswords, setShowPortalPasswords] = useState(false);
  const [taxSqlPreviewOnly, setTaxSqlPreviewOnly] = useState(false);
  type TaxSqlBrowserProgress =
    | { active: false }
    | { active: true; phase: TaxSqlFolderImportProgressPhase; current: number; total: number };
  const [taxSqlBrowserProgress, setTaxSqlBrowserProgress] = useState<TaxSqlBrowserProgress>({
    active: false,
  });

  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [form, setForm] = useState<ClientSavePayload>({ ...EMPTY_SAVE });
  /** Πρόχειρο αντιγραφής πεδίων πυλών · σύντομο banner. */
  const [portalCopyBanner, setPortalCopyBanner] = useState<string | null>(null);

  const fetchList = useCallback(
    async (off: number, query: string) => {
      if (!window.kronos) return;
      setLoading(true);
      try {
        const r = await window.kronos.clientsList({
          search: query.trim(),
          limit: PAGE_SIZE,
          offset: off,
        });
        if (!r.ok) {
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (c) => c ?? t('errors.listFailed'),
              (key) => String(t(key))
            ),
          });
          setRows([]);
          setTotal(0);
          return;
        }
        setRows(r.rows);
        setTotal(r.total);
        setOffset(off);
        setSearch(query);
      } catch (e) {
        setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
        setRows([]);
        setTotal(0);
      } finally {
        setLoading(false);
      }
    },
    [t]
  );

  const applySnapshotImportUi = useCallback(
    async (r: ClientImportResult) => {
      if (!window.kronos) return;
      if (!r.ok) {
        if (r.error !== 'cancelled') {
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (code) => clientsImportError(code, t),
              (key) => String(t(key))
            ),
          });
        }
        return;
      }
      const id = r.clientId;
      const ob = r.obligationsImported ?? 0;
      const di = r.documentsImported ?? 0;
      const ds = r.documentsSkipped ?? 0;
      setBanner({
        kind: 'ok',
        text: t('clients.bannerImported', {
          suffix: id != null ? ` #${formatInteger(id)}` : '',
          ob: formatInteger(ob),
          di: formatInteger(di),
          ds: formatInteger(ds),
        }),
      });
      if (id != null) {
        onClientFocus?.(id);
        setSearchDraft('');
        await fetchList(0, '');
        const gr = await window.kronos.clientsGet({ id });
        if (gr.ok && gr.client) {
          setSelectedId(id);
          setForm(entityToForm(gr.client));
        } else {
          setSelectedId(id);
          setBanner({
            kind: 'ok',
            text: t('clients.bannerImportedFormFail', {
              id: formatInteger(id),
              reason: ipcFieldErrorMessage(
                gr.error,
                (code) => clientsMutationError(code, t),
                (key) => String(t(key))
              ),
            }),
          });
        }
      }
    },
    [fetchList, formatInteger, onClientFocus, t]
  );

  useEffect(() => {
    void fetchList(0, '');
  }, [fetchList]);

  useEffect(() => {
    const unsub = window.kronos?.onClientsImportResult?.((res) => {
      void applySnapshotImportUi(res);
    });
    return () => unsub?.();
  }, [applySnapshotImportUi]);

  useEffect(() => {
    const unsub = window.kronos?.onTaxSqlFolderImportOk?.((_r) => {
      setSelectedId(null);
      onClientFocus?.(null);
      setForm({ ...EMPTY_SAVE });
      setBanner(null);
      void fetchList(0, '');
      setSearchDraft('');
    });
    return () => unsub?.();
  }, [fetchList, onClientFocus]);

  useEffect(() => {
    setShowPortalPasswords(false);
    setPortalCopyBanner(null);
  }, [selectedId]);

  useEffect(() => {
    if (!portalCopyBanner) return;
    const tid = window.setTimeout(() => setPortalCopyBanner(null), 2400);
    return () => clearTimeout(tid);
  }, [portalCopyBanner]);

  async function copyPortalClipboard(value: string | null | undefined) {
    const txt = String(value ?? '').trim();
    if (!txt) return;
    try {
      await navigator.clipboard.writeText(txt);
      setPortalCopyBanner(String(t('clients.portalCopiedToast')));
    } catch {
      setPortalCopyBanner(String(t('clients.portalCopyFailed')));
    }
  }

  async function rowClick(row: ClientListItem) {
    setSelectedId(row.Id);
    onClientFocus?.(row.Id);
    setBanner(null);
    if (!window.kronos) return;
    setLoading(true);
    try {
      const r = await window.kronos.clientsGet({ id: row.Id });
      if (!r.ok || !r.client) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (code) => clientsMutationError(code, t),
            (key) => String(t(key))
          ),
        });
        setForm({ ...EMPTY_SAVE });
        setSelectedId(null);
        onClientFocus?.(null);
        return;
      }
      setForm(entityToForm(r.client));
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  function newClient() {
    setSelectedId(null);
    onClientFocus?.(null);
    setForm({ ...EMPTY_SAVE });
    setBanner({ kind: 'ok', text: t('clients.bannerNewDraft') });
  }

  async function saveClient(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    if (!window.kronos) return;
    setBanner(null);
    if (!form.Name.trim() || !form.AFM.trim()) {
      setBanner({ kind: 'err', text: t('clients.bannerNameVatRequired') });
      return;
    }
    setLoading(true);
    try {
      if (selectedId == null) {
        const r = await window.kronos.clientsCreate(form);
        if (!r.ok) {
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (code) => clientsMutationError(code, t),
              (key) => String(t(key))
            ),
          });
          return;
        }
        setBanner({
          kind: 'ok',
          text: t('clients.bannerSaved', {
            id:
              typeof r.id === 'number' && Number.isFinite(r.id)
                ? formatInteger(r.id)
                : String(r.id ?? t('ui.dash')),
          }),
        });
        setSelectedId(null);
        setForm({ ...EMPTY_SAVE });
        onClientFocus?.(null);
        await fetchList(0, search);
        setSearchDraft(search);
        return;
      }
      const r = await window.kronos.clientsUpdate({ id: selectedId, ...form });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (code) => clientsMutationError(code, t),
            (key) => String(t(key))
          ),
        });
        return;
      }
      setBanner({ kind: 'ok', text: t('clients.bannerUpdated') });
      await fetchList(offset, search);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function deleteSelected() {
    if (selectedId == null || !window.kronos) return;
    if (!window.confirm(t('clients.confirmDelete'))) return;
    setLoading(true);
    setBanner(null);
    try {
      const r = await window.kronos.clientsDelete({ id: selectedId });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (code) => clientsMutationError(code, t),
            (key) => String(t(key))
          ),
        });
        return;
      }
      setSelectedId(null);
      setForm({ ...EMPTY_SAVE });
      setBanner({ kind: 'ok', text: t('clients.bannerDeleted') });
      onClientFocus?.(null);

      let nextOffset = offset;
      if (rows.length <= 1 && offset >= PAGE_SIZE) {
        nextOffset = Math.max(0, offset - PAGE_SIZE);
      }
      await fetchList(nextOffset, search);
      setSearchDraft(search);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function exportSelectedZip() {
    if (selectedId == null || !window.kronos) return;
    setBanner(null);
    setLoading(true);
    try {
      const r = await window.kronos.clientsExportZip({ clientId: selectedId });
      if (!r.ok) {
        if (r.error === 'cancelled') {
          /* ήσυχη ακύρωση */
        } else {
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (code) => clientsExportZipError(code, t),
              (key) => String(t(key))
            ),
          });
        }
        return;
      }
      setBanner({
        kind: 'ok',
        text: t('clients.bannerZipOk', { pathPart: r.savedPath ? `: ${r.savedPath}` : '' }),
      });
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function exportSelectedSnapshot() {
    if (selectedId == null || !window.kronos) return;
    setBanner(null);
    setLoading(true);
    try {
      const r = await window.kronos.clientsExport({ clientId: selectedId });
      if (!r.ok) {
        if (r.error === 'cancelled') {
          /* ήσυχη ακύρωση διαλόγου */
        } else {
          setBanner({
            kind: 'err',
            text: ipcFieldErrorMessage(
              r.error,
              (code) => clientsExportSnapshotError(code, t),
              (key) => String(t(key))
            ),
          });
        }
        return;
      }
      setBanner({
        kind: 'ok',
        text: t('clients.bannerJsonOk', { pathPart: r.savedPath ? `: ${r.savedPath}` : '' }),
      });
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function importSnapshot() {
    if (!window.kronos) return;
    setBanner(null);
    setLoading(true);
    try {
      const r = await window.kronos.clientsImport();
      await applySnapshotImportUi(r);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function importTaxSqlFolderFromDisk() {
    if (!window.kronos) return;
    setBanner(null);
    setLoading(true);
    setTaxSqlBrowserProgress({ active: false });
    const unsubProgress =
      typeof window.kronos.onTaxSqlFolderImportProgress === 'function'
        ? window.kronos.onTaxSqlFolderImportProgress((p) => {
            setTaxSqlBrowserProgress({
              active: true,
              phase: p.phase,
              current: p.current,
              total: Math.max(0, p.total),
            });
          })
        : null;
    try {
      const r = await window.kronos.clientsImportTaxSqlFolder({
        previewOnly: taxSqlPreviewOnly,
      });
      if (!r.ok) {
        if (r.error === 'cancelled') return;
        if (r.error === 'session_required') {
          setBanner({
            kind: 'err',
            text: `${t('clients.errors.tax_sql.session_required')} ${t('clients.errors.tax_sql.hintFiles')}`,
          });
          return;
        }
        if (r.error === 'invalid_payload') {
          setBanner({ kind: 'err', text: t('clients.errors.tax_sql.invalid_payload') });
          return;
        }
        setBanner({
          kind: 'err',
          text: `${t('clients.errors.tax_sql.failed', { message: r.error ?? t('ui.dash') })} ${t('clients.errors.tax_sql.hintFiles')}`,
        });
        return;
      }
      if (r.dryRun) {
        setBanner({
          kind: 'ok',
          text: t('clients.bannerTaxSqlPreview', {
            parties: formatInteger(r.parties),
            oblDoc: formatInteger(r.obligationsDocuments),
            oblCal: formatInteger(r.obligationsCalendar),
            docIns: formatInteger(r.documentsInserted),
            blob: formatInteger(r.documentBlobFilesWritten),
          }),
        });
        return;
      }
      setBanner({
        kind: 'ok',
        text: t('clients.bannerTaxSqlOk', {
          parties: formatInteger(r.parties),
          oblDoc: formatInteger(r.obligationsDocuments),
          oblCal: formatInteger(r.obligationsCalendar),
          docIns: formatInteger(r.documentsInserted),
          blob: formatInteger(r.documentBlobFilesWritten),
        }),
      });
      setSelectedId(null);
      setForm({ ...EMPTY_SAVE });
      onClientFocus?.(null);
      await fetchList(0, '');
      setSearchDraft('');
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      unsubProgress?.();
      setTaxSqlBrowserProgress({ active: false });
      setLoading(false);
    }
  }

  async function applySearch(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    setBanner(null);
    const q = searchDraft.trim();
    setSearchDraft(q);
    await fetchList(0, q);
  }

  const start = total === 0 ? 0 : offset + 1;
  const end = Math.min(offset + rows.length, total);
  const canPrev = offset > 0 && !loading;
  const canNext = offset + rows.length < total && !loading;

  async function prevPage() {
    await fetchList(Math.max(0, offset - PAGE_SIZE), search);
  }

  async function nextPage() {
    await fetchList(offset + PAGE_SIZE, search);
  }

  if (!k) {
    return <p className="msg-error">{t('clients.needsElectron')}</p>;
  }

  return (
    <section className="card clients-card">
      <div className="clients-toolbar">
        <h2 className="clients-toolbar-title">{t('clients.title')}</h2>
        <div className="clients-toolbar-actions">
          <button
            type="button"
            className="btn-secondary"
            disabled={loading}
            onClick={() => void importTaxSqlFolderFromDisk()}
          >
            {taxSqlPreviewOnly ? t('clients.importTaxSqlPreview') : t('clients.importTaxSqlFolder')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading}
            onClick={() => void importSnapshot()}
          >
            {t('clients.importSnapshot')}
          </button>
          <button type="button" className="btn-secondary" onClick={() => void newClient()}>
            {t('clients.newClient')}
          </button>
        </div>
      </div>

      <label className="clients-tax-sql-options">
        <input
          type="checkbox"
          checked={taxSqlPreviewOnly}
          onChange={(e) => setTaxSqlPreviewOnly(e.target.checked)}
          disabled={loading}
        />
        <span>{t('clients.taxSqlPreviewOnlyLabel')}</span>
      </label>

      <p className="muted small clients-tax-sql-hint">{t('clients.taxSqlFolderHint')}</p>

      {taxSqlBrowserProgress.active ? (
        <div className="clients-tax-sql-progress" role="status" aria-live="polite">
          <progress
            className="clients-tax-sql-progress-bar"
            max={Math.max(1, taxSqlBrowserProgress.total || 1)}
            value={
              taxSqlBrowserProgress.phase === 'done'
                ? Math.max(1, taxSqlBrowserProgress.total || 1)
                : taxSqlBrowserProgress.current
            }
          />
          <span className="muted small clients-tax-sql-progress-caption">
            {String(t(`clients.taxSqlPhase.${taxSqlBrowserProgress.phase}`))} ·{' '}
            {formatInteger(taxSqlBrowserProgress.current)} /{' '}
            {formatInteger(Math.max(1, taxSqlBrowserProgress.total || 1))}
          </span>
        </div>
      ) : null}

      <form onSubmit={(e) => void applySearch(e)} className="clients-search">
        <input
          type="search"
          value={searchDraft}
          onChange={(e) => setSearchDraft(e.target.value)}
          placeholder={String(t('clients.searchPlaceholder'))}
          aria-label={String(t('clients.searchAria'))}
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
              <th>{t('clients.tableId')}</th>
              <th>{t('clients.tableName')}</th>
              <th>{t('clients.tableVat')}</th>
              <th>{t('clients.tablePhone')}</th>
              <th>{t('clients.email')}</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr
                key={row.Id}
                className={row.Id === selectedId ? 'row-selected' : undefined}
                onClick={() => void rowClick(row)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    void rowClick(row);
                  }
                }}
                tabIndex={0}
                role="button"
              >
                <td>{formatInteger(row.Id)}</td>
                <td>{row.Name}</td>
                <td>{row.AFM}</td>
                <td>{row.Phone ?? t('ui.dash')}</td>
                <td>{row.Email ?? t('ui.dash')}</td>
              </tr>
            ))}
            {!loading && rows.length === 0 ? (
              <tr>
                <td colSpan={5} className="muted">
                  {t('clients.emptyRows')}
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

      <h3 className="clients-form-heading">
        {selectedId == null
          ? t('clients.formSelectOrNew')
          : t('clients.editNumbered', { id: formatInteger(selectedId) })}
      </h3>
      <form onSubmit={(e) => void saveClient(e)} className="form-grid">
        <label>
          {t('clients.nameRequired')}
          <input
            required
            value={form.Name}
            onChange={(e) => setForm((s) => ({ ...s, Name: e.target.value }))}
          />
        </label>
        <label>
          {t('clients.vatRequired')}
          <input
            required
            value={form.AFM}
            onChange={(e) => setForm((s) => ({ ...s, AFM: e.target.value }))}
          />
        </label>
        <label>
          {t('clients.phone')}
          <input value={form.Phone} onChange={(e) => setForm((s) => ({ ...s, Phone: e.target.value }))} />
        </label>
        <label>
          {t('clients.email')}
          <input
            type="email"
            value={form.Email}
            onChange={(e) => setForm((s) => ({ ...s, Email: e.target.value }))}
          />
        </label>

        <details className="details-more">
          <summary>{t('clients.moreFields')}</summary>
          <div className="form-grid-inner">
            <label>
              {t('clients.phone2')}
              <input
                value={form.Phone2}
                onChange={(e) => setForm((s) => ({ ...s, Phone2: e.target.value }))}
              />
            </label>
            <label>
              {t('clients.mobile')}
              <input
                value={form.Cellphone}
                onChange={(e) => setForm((s) => ({ ...s, Cellphone: e.target.value }))}
              />
            </label>
            <label className="span-2">
              {t('clients.jobAddress')}
              <input
                value={form.JobAddress}
                onChange={(e) => setForm((s) => ({ ...s, JobAddress: e.target.value }))}
              />
            </label>
            <label>
              {t('clients.cityWork')}
              <input
                value={form.JobCity}
                onChange={(e) => setForm((s) => ({ ...s, JobCity: e.target.value }))}
              />
            </label>
            <label>
              {t('clients.zipWork')}
              <input
                value={form.JobPostcode}
                onChange={(e) => setForm((s) => ({ ...s, JobPostcode: e.target.value }))}
              />
            </label>
            <label className="span-2">
              {t('clients.homeAddress')}
              <input
                value={form.HomeAddress}
                onChange={(e) => setForm((s) => ({ ...s, HomeAddress: e.target.value }))}
              />
            </label>
            <label>
              {t('clients.cityHome')}
              <input
                value={form.HomeCity}
                onChange={(e) => setForm((s) => ({ ...s, HomeCity: e.target.value }))}
              />
            </label>
            <label>
              {t('clients.zipHome')}
              <input
                value={form.HomePostcode}
                onChange={(e) => setForm((s) => ({ ...s, HomePostcode: e.target.value }))}
              />
            </label>
            <label className="span-2">
              {t('clients.generalAddress')}
              <input
                value={form.Address}
                onChange={(e) => setForm((s) => ({ ...s, Address: e.target.value }))}
              />
            </label>
            <label>
              {t('clients.taxOffice')}
              <input value={form.DOY} onChange={(e) => setForm((s) => ({ ...s, DOY: e.target.value }))} />
            </label>
            <label>
              {t('clients.occupation')}
              <input value={form.Job} onChange={(e) => setForm((s) => ({ ...s, Job: e.target.value }))} />
            </label>
            <label>
              {t('clients.amka')}
              <input value={form.AMKA} onChange={(e) => setForm((s) => ({ ...s, AMKA: e.target.value }))} />
            </label>
            <label>
              {t('clients.iban')}
              <input value={form.IBAN} onChange={(e) => setForm((s) => ({ ...s, IBAN: e.target.value }))} />
            </label>
            <label>
              {t('clients.bank')}
              <input value={form.Bank} onChange={(e) => setForm((s) => ({ ...s, Bank: e.target.value }))} />
            </label>
            <label className="span-2">
              {t('clients.notes')}
              <textarea
                rows={3}
                value={form.Notes}
                onChange={(e) => setForm((s) => ({ ...s, Notes: e.target.value }))}
              />
            </label>
          </div>
        </details>

        <details className="details-more">
          <summary>{t('clients.portalSection')}</summary>
          <div className="form-grid-inner">
            <p className="muted small span-2">{t('clients.portalHintForm')}</p>
            <label className="clients-portal-reveal-passwords span-2">
              <input
                type="checkbox"
                checked={showPortalPasswords}
                onChange={(e) => setShowPortalPasswords(e.target.checked)}
              />
              <span>{t('clients.portalRevealPasswords')}</span>
            </label>

            {portalCopyBanner ? (
              <p className="msg-info span-2 clients-portal-copy-toast" role="status" aria-live="polite">
                {portalCopyBanner}
              </p>
            ) : null}

            <div className="clients-portal-block-title">{t('clients.portalBlkTaxis')}</div>
            <label>
              {t('clients.portalUsername')}
              <span className="clients-portal-input-line">
                <input
                  autoComplete="off"
                  value={form.TaxisUsername ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, TaxisUsername: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.TaxisUsername ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.TaxisUsername)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>
            <label>
              {t('clients.portalPassword')}
              <span className="clients-portal-input-line">
                <input
                  type={showPortalPasswords ? 'text' : 'password'}
                  autoComplete={showPortalPasswords ? 'off' : 'new-password'}
                  value={form.TaxisPassword ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, TaxisPassword: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.TaxisPassword ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.TaxisPassword)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>

            <div className="clients-portal-block-title">{t('clients.portalBlkIntrastat')}</div>
            <label>
              {t('clients.portalUsername')}
              <span className="clients-portal-input-line">
                <input
                  autoComplete="off"
                  value={form.IntrastatUsername ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, IntrastatUsername: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.IntrastatUsername ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.IntrastatUsername)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>
            <label>
              {t('clients.portalPassword')}
              <span className="clients-portal-input-line">
                <input
                  type={showPortalPasswords ? 'text' : 'password'}
                  autoComplete={showPortalPasswords ? 'off' : 'new-password'}
                  value={form.IntrastatPassword ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, IntrastatPassword: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.IntrastatPassword ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.IntrastatPassword)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>

            <div className="clients-portal-block-title">{t('clients.portalBlkEstate')}</div>
            <label>
              {t('clients.portalUsername')}
              <span className="clients-portal-input-line">
                <input
                  autoComplete="off"
                  value={form.EstateUsername ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, EstateUsername: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.EstateUsername ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.EstateUsername)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>
            <label>
              {t('clients.portalPassword')}
              <span className="clients-portal-input-line">
                <input
                  type={showPortalPasswords ? 'text' : 'password'}
                  autoComplete={showPortalPasswords ? 'off' : 'new-password'}
                  value={form.EstatePassword ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, EstatePassword: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.EstatePassword ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.EstatePassword)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>

            <div className="clients-portal-block-title">{t('clients.portalBlkOaee')}</div>
            <label>
              {t('clients.portalUsername')}
              <span className="clients-portal-input-line">
                <input
                  autoComplete="off"
                  value={form.OAEEUsername ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, OAEEUsername: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.OAEEUsername ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.OAEEUsername)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>
            <label>
              {t('clients.portalPassword')}
              <span className="clients-portal-input-line">
                <input
                  type={showPortalPasswords ? 'text' : 'password'}
                  autoComplete={showPortalPasswords ? 'off' : 'new-password'}
                  value={form.OAEEPassword ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, OAEEPassword: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.OAEEPassword ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.OAEEPassword)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>

            <div className="clients-portal-block-title">{t('clients.portalBlkOaed')}</div>
            <label>
              {t('clients.portalUsername')}
              <span className="clients-portal-input-line">
                <input
                  autoComplete="off"
                  value={form.OAEDUsername ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, OAEDUsername: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.OAEDUsername ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.OAEDUsername)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>
            <label>
              {t('clients.portalPassword')}
              <span className="clients-portal-input-line">
                <input
                  type={showPortalPasswords ? 'text' : 'password'}
                  autoComplete={showPortalPasswords ? 'off' : 'new-password'}
                  value={form.OAEDPassword ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, OAEDPassword: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.OAEDPassword ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.OAEDPassword)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>

            <div className="clients-portal-block-title">{t('clients.portalBlkGemh')}</div>
            <label>
              {t('clients.portalUsername')}
              <span className="clients-portal-input-line">
                <input
                  autoComplete="off"
                  value={form.GEMHUsername ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, GEMHUsername: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.GEMHUsername ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.GEMHUsername)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>
            <label>
              {t('clients.portalPassword')}
              <span className="clients-portal-input-line">
                <input
                  type={showPortalPasswords ? 'text' : 'password'}
                  autoComplete={showPortalPasswords ? 'off' : 'new-password'}
                  value={form.GEMHPassword ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, GEMHPassword: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.GEMHPassword ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.GEMHPassword)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>

            <div className="clients-portal-block-title">{t('clients.portalBlkCloud')}</div>
            <label className="span-2">
              {t('clients.portalUsername')}
              <span className="clients-portal-input-line">
                <input
                  autoComplete="off"
                  value={form.CloudUsername ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, CloudUsername: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.CloudUsername ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.CloudUsername)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>

            <div className="clients-portal-block-title">{t('clients.portalBlkKeao')}</div>
            <label>
              {t('clients.portalUsername')}
              <span className="clients-portal-input-line">
                <input
                  autoComplete="off"
                  value={form.KEAOUsername ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, KEAOUsername: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.KEAOUsername ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.KEAOUsername)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>
            <label>
              {t('clients.portalPassword')}
              <span className="clients-portal-input-line">
                <input
                  type={showPortalPasswords ? 'text' : 'password'}
                  autoComplete={showPortalPasswords ? 'off' : 'new-password'}
                  value={form.KEAOPassword ?? ''}
                  onChange={(e) => setForm((s) => ({ ...s, KEAOPassword: e.target.value }))}
                />
                <button
                  type="button"
                  className="btn-secondary btn-portal-copy"
                  disabled={loading || !(form.KEAOPassword ?? '').trim()}
                  title={String(t('clients.portalCopy'))}
                  aria-label={String(t('clients.portalCopy'))}
                  onClick={() => void copyPortalClipboard(form.KEAOPassword)}
                >
                  {t('clients.portalCopy')}
                </button>
              </span>
            </label>
          </div>
        </details>

        <div className="form-actions">
          <button type="submit" disabled={loading}>
            {t('ui.save')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading || selectedId == null}
            onClick={() => void exportSelectedSnapshot()}
          >
            {t('clients.exportJson')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading || selectedId == null}
            onClick={() => void exportSelectedZip()}
          >
            {t('clients.exportZip')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading || selectedId == null}
            onClick={() => void deleteSelected()}
          >
            {t('ui.delete')}
          </button>
        </div>
      </form>
    </section>
  );
}
