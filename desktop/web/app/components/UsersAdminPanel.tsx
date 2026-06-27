'use client';

import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import type { TFunction } from 'i18next';

import { ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import { useLocaleFormatters } from '@/app/lib/locale-format';
import type {
  UsersAdminCreateError,
  UsersAdminDeleteError,
  UsersAdminRow,
  UsersAdminSetPasswordError,
} from '../../../shared/ipc';

function mapCreateErr(t: TFunction, code?: UsersAdminCreateError): string {
  switch (code) {
    case 'session_required':
      return String(t('usersAdmin.errors.session_required'));
    case 'forbidden':
      return String(t('usersAdmin.errors.forbidden'));
    case 'duplicate_username':
      return String(t('usersAdmin.errors.duplicate_username'));
    case 'weak_password':
      return String(t('usersAdmin.errors.weak_password'));
    case 'invalid':
      return String(t('usersAdmin.errors.invalid'));
    default:
      return String(t('usersAdmin.errors.generic'));
  }
}

function mapDeleteErr(t: TFunction, code?: UsersAdminDeleteError): string {
  switch (code) {
    case 'session_required':
      return String(t('usersAdmin.errors.session_required'));
    case 'forbidden':
      return String(t('usersAdmin.errors.forbidden'));
    case 'not_found':
      return String(t('usersAdmin.errors.not_found'));
    case 'cannot_delete_self':
      return String(t('usersAdmin.errors.cannot_delete_self'));
    case 'cannot_delete_last_user':
      return String(t('usersAdmin.errors.cannot_delete_last_user'));
    case 'cannot_delete_last_admin':
      return String(t('usersAdmin.errors.cannot_delete_last_admin'));
    case 'invalid':
      return String(t('usersAdmin.errors.invalid'));
    default:
      return String(t('usersAdmin.errors.generic'));
  }
}

function mapPwErr(t: TFunction, code?: UsersAdminSetPasswordError): string {
  switch (code) {
    case 'session_required':
      return String(t('usersAdmin.errors.session_required'));
    case 'forbidden':
      return String(t('usersAdmin.errors.forbidden'));
    case 'not_found':
      return String(t('usersAdmin.errors.not_found'));
    case 'weak_password':
      return String(t('usersAdmin.errors.weak_password'));
    case 'invalid':
      return String(t('usersAdmin.errors.invalid'));
    default:
      return String(t('usersAdmin.errors.generic'));
  }
}

export type UsersAdminPanelProps = {
  /** Για έμφαση γραμμής συνδεδεμένου χρήστη. */
  currentUsername?: string;
};

export function UsersAdminPanel({ currentUsername }: UsersAdminPanelProps) {
  const k = typeof window !== 'undefined' ? window.kronos : undefined;
  const { t } = useTranslation('common');
  const { formatInteger, formatLocalDateTime } = useLocaleFormatters();

  const [rows, setRows] = useState<UsersAdminRow[]>([]);
  const [loading, setLoading] = useState(false);
  const [banner, setBanner] = useState<{ kind: 'ok' | 'err'; text: string } | null>(null);
  const [locked, setLocked] = useState(false);

  const [newUsername, setNewUsername] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [newRole, setNewRole] = useState<'accountant' | 'admin'>('accountant');

  const [pwUserId, setPwUserId] = useState<number | null>(null);
  const [pw1, setPw1] = useState('');
  const [pw2, setPw2] = useState('');
  const [pwMustChange, setPwMustChange] = useState(true);

  const reload = useCallback(async () => {
    if (!window.kronos) return;
    setLoading(true);
    setBanner(null);
    try {
      const r = await window.kronos.usersAdminList();
      if (!r.ok) {
        const code = r.error ?? 'session_required';
        const fb = code === 'forbidden';
        setLocked(fb);
        setRows([]);
        setBanner({
          kind: 'err',
          text: fb ? String(t('usersAdmin.forbiddenHint')) : String(t('usersAdmin.errors.session_required')),
        });
        return;
      }
      setLocked(false);
      setRows(r.rows ?? []);
      setBanner(null);
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
      setRows([]);
    } finally {
      setLoading(false);
    }
  }, [t]);

  useEffect(() => {
    void reload();
  }, [reload]);

  async function onCreate(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    if (!window.kronos || locked) return;
    setBanner(null);
    setLoading(true);
    try {
      const r = await window.kronos.usersAdminCreate({
        username: newUsername.trim(),
        password: newPassword,
        role: newRole,
      });
      if (!r.ok) {
        setBanner({ kind: 'err', text: mapCreateErr(t, r.error) });
        return;
      }
      setNewUsername('');
      setNewPassword('');
      setNewRole('accountant');
      setBanner({ kind: 'ok', text: String(t('usersAdmin.createdOk')) });
      await reload();
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function onDelete(id: number, username: string) {
    if (!window.kronos || locked) return;
    if (!window.confirm(String(t('usersAdmin.confirmDelete', { user: username })))) return;
    setLoading(true);
    setBanner(null);
    try {
      const r = await window.kronos.usersAdminDelete({ id });
      if (!r.ok) {
        setBanner({ kind: 'err', text: mapDeleteErr(t, r.error) });
        return;
      }
      setBanner({ kind: 'ok', text: String(t('usersAdmin.deletedOk')) });
      await reload();
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  async function onResetPassword(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    if (!window.kronos || locked) return;
    if (pwUserId == null) {
      setBanner({ kind: 'err', text: String(t('usersAdmin.pickUserForReset')) });
      return;
    }
    if (pw1 !== pw2) {
      setBanner({ kind: 'err', text: String(t('usersAdmin.pwMismatch')) });
      return;
    }
    setLoading(true);
    setBanner(null);
    try {
      const r = await window.kronos.usersAdminSetPassword({
        userId: pwUserId,
        newPassword: pw1,
        mustChangePassword: pwMustChange,
      });
      if (!r.ok) {
        setBanner({ kind: 'err', text: mapPwErr(t, r.error) });
        return;
      }
      setPw1('');
      setPw2('');
      setBanner({ kind: 'ok', text: String(t('usersAdmin.passwordResetOk')) });
      await reload();
    } catch (e) {
      setBanner({ kind: 'err', text: ipcThrownUserMessage(e, (key) => String(t(key))) });
    } finally {
      setLoading(false);
    }
  }

  if (!k) {
    return null;
  }

  return (
    <section className="card users-admin-card">
      <h2>{t('usersAdmin.title')}</h2>
      <p className="muted small">{t('usersAdmin.intro')}</p>

      {banner ? <p className={banner.kind === 'ok' ? 'msg-info' : 'msg-error'}>{banner.text}</p> : null}

      {locked ? null : (
        <>
          <div className="users-admin-split">
            <form onSubmit={(e) => void onCreate(e)} className="form-grid-inner users-admin-form">
              <h3 className="users-admin-subh">{t('usersAdmin.newUserHeading')}</h3>
              <label>
                {t('usersAdmin.fieldUsername')}
                <input
                  value={newUsername}
                  onChange={(e) => setNewUsername(e.target.value)}
                  autoComplete="off"
                />
              </label>
              <label>
                {t('usersAdmin.fieldTempPassword')}
                <input
                  type="password"
                  value={newPassword}
                  onChange={(e) => setNewPassword(e.target.value)}
                  autoComplete="new-password"
                  minLength={8}
                />
              </label>
              <label>
                {t('usersAdmin.fieldRole')}
                <select
                  value={newRole}
                  onChange={(e) => setNewRole(e.target.value as 'admin' | 'accountant')}
                >
                  <option value="accountant">{t('usersAdmin.roleAccountant')}</option>
                  <option value="admin">{t('usersAdmin.roleAdmin')}</option>
                </select>
              </label>
              <button
                type="submit"
                disabled={loading || !newUsername.trim() || newPassword.trim().length < 8}
              >
                {t('usersAdmin.submitCreate')}
              </button>
            </form>

            <form onSubmit={(e) => void onResetPassword(e)} className="form-grid-inner users-admin-form">
              <h3 className="users-admin-subh">{t('usersAdmin.resetHeading')}</h3>
              <label>
                {t('usersAdmin.resetPickUser')}
                <select
                  value={pwUserId == null ? '' : String(pwUserId)}
                  onChange={(e) => {
                    const v = e.target.value;
                    setPwUserId(v === '' ? null : Number(v));
                  }}
                >
                  <option value="">—</option>
                  {rows.map((r) => (
                    <option key={r.Id} value={r.Id}>
                      {r.Username} ({r.Role})
                    </option>
                  ))}
                </select>
              </label>
              <label>
                {t('usersAdmin.fieldNewPw')}
                <input type="password" value={pw1} onChange={(e) => setPw1(e.target.value)} minLength={8} />
              </label>
              <label>
                {t('usersAdmin.fieldNewPwRepeat')}
                <input type="password" value={pw2} onChange={(e) => setPw2(e.target.value)} minLength={8} />
              </label>
              <label className="users-admin-checkbox-row">
                <input
                  type="checkbox"
                  checked={pwMustChange}
                  onChange={(e) => setPwMustChange(e.target.checked)}
                />
                <span>{t('usersAdmin.mustChangeOnLogin')}</span>
              </label>
              <button type="submit" disabled={loading || pw1.trim().length < 8}>
                {t('usersAdmin.submitReset')}
              </button>
            </form>
          </div>

          <div className="table-wrap users-admin-table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>{t('usersAdmin.tableId')}</th>
                  <th>{t('usersAdmin.tableUsername')}</th>
                  <th>{t('usersAdmin.tableRole')}</th>
                  <th>{t('usersAdmin.tableMustChange')}</th>
                  <th>{t('usersAdmin.tableCreated')}</th>
                  <th>{t('usersAdmin.tableActions')}</th>
                </tr>
              </thead>
              <tbody>
                {loading && rows.length === 0 ? (
                  <tr>
                    <td colSpan={6} className="muted">
                      {t('ui.loadingSuffix')}
                    </td>
                  </tr>
                ) : null}
                {!loading && rows.length === 0 ? (
                  <tr>
                    <td colSpan={6} className="muted">
                      {t('usersAdmin.empty')}
                    </td>
                  </tr>
                ) : null}
                {rows.map((r) => (
                  <tr
                    key={r.Id}
                    className={
                      currentUsername?.trim().toLowerCase() === r.Username.trim().toLowerCase()
                        ? 'row-highlight-self'
                        : undefined
                    }
                  >
                    <td>{formatInteger(r.Id)}</td>
                    <td>{r.Username}</td>
                    <td>{r.Role}</td>
                    <td>{r.MustChangePassword ? t('ui.yes') : t('ui.no')}</td>
                    <td>{formatLocalDateTime(r.CreatedAt)}</td>
                    <td>
                      <button
                        type="button"
                        className="btn-secondary btn-small"
                        disabled={loading}
                        onClick={() => void onDelete(r.Id, r.Username)}
                      >
                        {t('usersAdmin.actionDelete')}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </section>
  );
}
