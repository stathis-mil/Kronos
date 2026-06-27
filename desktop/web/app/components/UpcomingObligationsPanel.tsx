'use client';

import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';

import { useLocaleFormatters } from '@/app/lib/locale-format';
import { ipcFieldErrorMessage, ipcReasonMessage, ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import { obligationCategoryLabel, obligationStatusLabel } from '@/app/lib/obligations-display';
import type { ObligationUpcomingRow } from '../../../shared/ipc';

export type UpcomingObligationsPanelProps = {
  focusedClientId: number | null;
  onPickClient?: (clientId: number) => void;
};

type Scope = 'all' | 'selected';

export function UpcomingObligationsPanel({ focusedClientId, onPickClient }: UpcomingObligationsPanelProps) {
  const k = typeof window !== 'undefined' ? window.kronos : undefined;
  const { t } = useTranslation('common');
  const { formatCalendarDate, formatInteger } = useLocaleFormatters();
  const [withinDays, setWithinDays] = useState(14);
  const [scope, setScope] = useState<Scope>('all');
  const [rows, setRows] = useState<ObligationUpcomingRow[]>([]);
  const [loading, setLoading] = useState(false);
  const [banner, setBanner] = useState<{ kind: 'ok' | 'err'; text: string } | null>(null);

  const load = useCallback(async () => {
    if (!window.kronos) return;
    const clientId = scope === 'selected' ? focusedClientId : null;
    if (scope === 'selected' && clientId == null) {
      setRows([]);
      setBanner(null);
      return;
    }
    setLoading(true);
    setBanner(null);
    try {
      const r = await window.kronos.obligationsUpcoming({ clientId: clientId ?? null, withinDays });
      if (!r.ok) {
        setBanner({
          kind: 'err',
          text: ipcFieldErrorMessage(
            r.error,
            (c) => c ?? t('upcoming.loadFailed'),
            (key) => String(t(key))
          ),
        });
        setRows([]);
        return;
      }
      setRows(r.rows);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
      setRows([]);
    } finally {
      setLoading(false);
    }
  }, [scope, focusedClientId, withinDays, t]);

  useEffect(() => {
    void load();
  }, [load]);

  async function notifyWindowsNow() {
    if (!window.kronos) return;
    if (scope === 'selected' && focusedClientId == null) return;
    setLoading(true);
    setBanner(null);
    try {
      const r = await window.kronos.obligationsNotify({
        force: true,
        withinDays,
        clientId: scope === 'selected' ? focusedClientId : null,
      });
      if (!r.ok) {
        const msg = ipcReasonMessage(
          r.reason,
          (reason) =>
            reason === 'not_supported'
              ? t('upcoming.notifyNotSupported')
              : reason === 'show_failed'
                ? t('upcoming.notifyShowFailed')
                : (reason ?? t('upcoming.notifyFailure')),
          (key) => String(t(key))
        );
        setBanner({ kind: 'err', text: msg });
        return;
      }
      if (r.shown) {
        setBanner({
          kind: 'ok',
          text: t('upcoming.notifyOkShown', { count: formatInteger(r.count) }),
        });
        return;
      }
      if (r.reason === 'empty') {
        setBanner({
          kind: 'ok',
          text: t('upcoming.notifyEmpty'),
        });
        return;
      }
      setBanner({
        kind: 'ok',
        text: t('upcoming.notifySilent', {
          reason: r.reason ?? t('upcoming.unknownReason'),
        }),
      });
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  if (!k) {
    return null;
  }

  const listError = banner?.kind === 'err';
  const showEmptyRow =
    !loading && rows.length === 0 && !listError && !(scope === 'selected' && focusedClientId == null);

  return (
    <section className="card upcoming-ob-card">
      <div className="clients-toolbar">
        <div>
          <h2 style={{ margin: 0 }}>{t('upcoming.title')}</h2>
          <p className="muted small" style={{ margin: '0.35rem 0 0' }}>
            {t('upcoming.subtitle', { days: formatInteger(withinDays) })}
          </p>
        </div>
      </div>

      <div className="form-grid" style={{ marginBottom: '0.75rem' }}>
        <label>
          {t('upcoming.windowDays')}
          <select value={withinDays} onChange={(e) => setWithinDays(Number(e.target.value))}>
            <option value={7}>7</option>
            <option value={14}>14</option>
            <option value={30}>30</option>
          </select>
        </label>
        <label>
          {t('upcoming.scope')}
          <select value={scope} onChange={(e) => setScope(e.target.value as Scope)}>
            <option value="all">{t('upcoming.scopeAll')}</option>
            <option value="selected">{t('upcoming.scopeSelected')}</option>
          </select>
        </label>
        <div className="form-actions span-2" style={{ alignItems: 'end', flexWrap: 'wrap', gap: '0.5rem' }}>
          <button type="button" className="btn-secondary" disabled={loading} onClick={() => void load()}>
            {t('upcoming.refresh')}
          </button>
          <button
            type="button"
            className="btn-secondary"
            disabled={loading || (scope === 'selected' && focusedClientId == null)}
            title={String(t('upcoming.notifyTooltip'))}
            onClick={() => void notifyWindowsNow()}
          >
            {t('upcoming.notifyWindows')}
          </button>
        </div>
      </div>

      {scope === 'selected' && focusedClientId == null ? (
        <p className="muted small">{t('upcoming.pickClientFirst')}</p>
      ) : null}

      {banner ? <p className={banner.kind === 'ok' ? 'msg-info' : 'msg-error'}>{banner.text}</p> : null}

      <div className="table-wrap">
        <table className="data-table">
          <thead>
            <tr>
              <th>{t('upcoming.colDue')}</th>
              <th>{t('upcoming.colClient')}</th>
              <th>{t('upcoming.colTitle')}</th>
              <th>{t('upcoming.colCategoryShort')}</th>
              <th>{t('upcoming.colStatusShort')}</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.ObligationId}>
                <td>{formatCalendarDate(row.DueDate)}</td>
                <td className="small">
                  {row.ClientName} <span className="muted">({row.ClientAFM})</span>
                </td>
                <td>{row.Title}</td>
                <td className="small">{obligationCategoryLabel(row.Category, t)}</td>
                <td>{obligationStatusLabel(row.Status, t)}</td>
                <td>
                  {onPickClient ? (
                    <button
                      type="button"
                      className="btn-secondary"
                      style={{ fontSize: '0.85rem', padding: '0.2rem 0.5rem' }}
                      onClick={() => onPickClient(row.ClientId)}
                    >
                      {t('upcoming.focusBtn')}
                    </button>
                  ) : null}
                </td>
              </tr>
            ))}
            {showEmptyRow ? (
              <tr>
                <td colSpan={6} className="muted">
                  {t('upcoming.emptyInRange')}
                </td>
              </tr>
            ) : null}
          </tbody>
        </table>
      </div>
      {loading ? <p className="muted small">{t('upcoming.loadingFooter')}</p> : null}
    </section>
  );
}
