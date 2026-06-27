'use client';

import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useTranslation } from 'react-i18next';

import type { TryLoginResult } from '../../shared/ipc';
import { parseUpdatesGetStatusResult } from '../../shared/updates-ipc-parse';

import { ipcThrownUserMessage } from '@/app/lib/ipc-errors';
import { useLocaleFormatters } from '@/app/lib/locale-format';
import { setUiLocale } from '@/app/lib/i18n';

import { ClientsPanel } from './components/ClientsPanel';
import { ObligationsPanel } from './components/ObligationsPanel';
import { DocumentsPanel } from './components/DocumentsPanel';
import { UpcomingObligationsPanel } from './components/UpcomingObligationsPanel';
import { AuditLogsPanel } from './components/AuditLogsPanel';
import { BackupPanel } from './components/BackupPanel';
import { UsersAdminPanel } from './components/UsersAdminPanel';
import UpdatesControls from './components/UpdatesControls';

type AuthPhase = 'loggedOut' | 'mustChangePassword' | 'inApp';

export default function HomePage() {
  const { t, i18n } = useTranslation('common');
  const { formatInteger } = useLocaleFormatters();

  const [health, setHealth] = useState(() => t('system.loading'));
  const [dbPath, setDbPath] = useState<string>('—');
  /** Επιπλέον γραμμές διαγνωστικών (φάκελος userData, migrations). */
  const [diagExtra, setDiagExtra] = useState<string>('');
  const [ipcOk, setIpcOk] = useState(false);

  const [phase, setPhase] = useState<AuthPhase>('loggedOut');
  const [loggedInUser, setLoggedInUser] = useState<string>('');
  const [loginBanner, setLoginBanner] = useState<string>('');

  const [pwdInfo, setPwdInfo] = useState<string>('');
  const [pwdError, setPwdError] = useState<string>('');

  const [focusedClientId, setFocusedClientId] = useState<number | null>(null);

  const translateLoginFailure = useCallback(
    (r: TryLoginResult): string => {
      if (r.success) return '';
      switch (r.reason) {
        case 'invalid':
          return t('login.errors.invalid');
        case 'locked':
          return t('login.errors.locked');
        case 'bad_credentials':
          return t('login.errors.bad_credentials');
        default:
          return t('login.errors.rejected');
      }
    },
    [t]
  );

  const translateChangePwdFailure = useCallback(
    (reason?: string): string => {
      switch (reason) {
        case 'invalid':
          return t('changePassword.errors.invalid');
        case 'weak_password':
          return t('changePassword.errors.weak_password');
        case 'same_as_old':
          return t('changePassword.errors.same_as_old');
        case 'bad_credentials':
          return t('changePassword.errors.bad_credentials');
        case 'user_not_found':
          return t('changePassword.errors.user_not_found');
        case 'invalid_payload':
          return t('changePassword.errors.invalid_payload');
        case 'session_required':
          return t('changePassword.reason_session_required');
        case 'username_mismatch':
          return t('changePassword.reason_username_mismatch');
        default:
          return t('changePassword.errors.generic');
      }
    },
    [t]
  );

  useEffect(() => {
    let cancelled = false;
    async function run() {
      const k = typeof window !== 'undefined' ? window.kronos : undefined;
      if (!k) {
        if (!cancelled) {
          setIpcOk(false);
          setDiagExtra('');
          setHealth(
            [t('system.noElectronLine1'), t('system.noElectronInstall'), t('system.noElectronDev')].join('\n')
          );
        }
        return;
      }
      setIpcOk(true);
      if (!cancelled) setHealth(t('system.loading'));
      try {
        const [p, paths, db] = await Promise.all([k.ping(), k.getPaths(), k.getDbStatus()]);
        let appVer = '?';
        try {
          appVer = await k.getVersion();
        } catch {
          /* */
        }
        if (cancelled) return;
        setHealth(
          t('system.healthOnline', {
            electron: p.electron,
            node: p.node,
            appVer,
            wal: db.ok ? db.wal : '—',
          })
        );
        setDbPath(db.ok ? db.path : (db.error ?? paths.dbFile));
        const parts = [`${t('system.userDataFolder')}\n${paths.userData}`];
        if (paths.logFile) {
          parts.push(`${t('system.logFileLabel')}\n${paths.logFile}`);
        }
        if (db.ok) parts.push(t('system.migrationsCount', { count: formatInteger(db.migrationCount) }));
        if (k.updatesGetStatus) {
          try {
            const st = parseUpdatesGetStatusResult(await k.updatesGetStatus());
            if (st?.supported && st.active) parts.push(t('system.updaterActive'));
            else if (st?.supported) parts.push(t('system.updaterInactive'));
          } catch {
            /* optional */
          }
        }
        setDiagExtra(parts.join('\n\n'));
      } catch (e) {
        if (!cancelled) {
          setHealth(
            t('system.healthIpcError', {
              message: e instanceof Error ? e.message : String(e),
            })
          );
          setDiagExtra('');
        }
      }
    }
    void run();
    return () => {
      cancelled = true;
    };
  }, [t, i18n.language, formatInteger]);

  function logout() {
    void (async () => {
      try {
        await window.kronos?.authLogout();
      } catch {
        /* αν δεν τρέχει Electron */
      }
    })();
    setPhase('loggedOut');
    setLoggedInUser('');
    setLoginBanner('');
    setPwdInfo('');
    setPwdError('');
    setFocusedClientId(null);
  }

  async function submitLogin(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    setLoginBanner('');
    const k = window.kronos;
    if (!k) {
      return;
    }
    const fd = new FormData(ev.currentTarget);
    const username = String(fd.get('username') ?? '').trim();
    const password = String(fd.get('password') ?? '');
    try {
      const r = await k.tryLogin({ username, password });
      if (!r.success) {
        setLoginBanner(translateLoginFailure(r));
        return;
      }
      setLoggedInUser(username);
      if (r.reason === 'must_change') {
        setPhase('mustChangePassword');
        setPwdError('');
        setPwdInfo(t('changePassword.mustChangeInfo'));
        return;
      }
      setPhase('inApp');
    } catch (e) {
      setLoginBanner(
        t('login.errors.generic', { message: ipcThrownUserMessage(e, (key) => String(t(key))) })
      );
    }
  }

  async function submitChangePassword(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault();
    setPwdError('');
    const k = window.kronos;
    if (!k) return;
    const fd = new FormData(ev.currentTarget);
    const currentPassword = String(fd.get('currentPassword') ?? '');
    const newPassword = String(fd.get('newPassword') ?? '');
    const newPassword2 = String(fd.get('newPassword2') ?? '');
    if (newPassword !== newPassword2) {
      setPwdError(t('changePassword.mismatch'));
      return;
    }
    try {
      const r = await k.changePassword({
        username: loggedInUser,
        currentPassword,
        newPassword,
      });
      if (!r.ok) {
        setPwdError(translateChangePwdFailure(r.reason));
        return;
      }
      setPhase('inApp');
      setPwdInfo('');
    } catch (e) {
      setPwdError(ipcThrownUserMessage(e, (key) => String(t(key))));
    }
  }

  return (
    <main className={`page ${phase === 'inApp' ? 'page-wide' : ''}`}>
      <header
        style={{
          marginBottom: '0.75rem',
          display: 'flex',
          flexWrap: 'wrap',
          gap: '0.5rem',
          alignItems: 'baseline',
        }}
      >
        <h1 style={{ margin: 0 }}>{t('brand.name')}</h1>
        <button
          type="button"
          className="muted small"
          title={String(t('login.switchLang'))}
          onClick={() => setUiLocale(i18n.language?.startsWith('en') ? 'el' : 'en')}
        >
          {i18n.language?.startsWith('en') ? t('language.el') : t('language.en')}
        </button>
      </header>
      <p className="muted">{t('app.tagline')}</p>

      {phase === 'loggedOut' ? (
        <section className="card">
          <h2>{t('system.sectionTitle')}</h2>
          <p className="prewrap">{health}</p>
          <p className="muted small">
            {t('system.dbLocationLabel')} {dbPath}
          </p>
          {diagExtra ? (
            <p className="prewrap muted small" style={{ marginTop: '0.5rem' }}>
              {diagExtra}
            </p>
          ) : null}
        </section>
      ) : null}

      {phase === 'loggedOut' && (
        <section className="card">
          <h2>{t('login.title')}</h2>
          <p className="muted small">{t('login.demoHint')}</p>
          {!ipcOk ? <p className="msg-error prewrap">{String(t('login.ipcBridgeMissing'))}</p> : null}
          {loginBanner ? <p className="msg-error">{loginBanner}</p> : null}
          <form onSubmit={(e) => void submitLogin(e)} className="form">
            <label>
              {String(t('login.username'))}
              <input name="username" defaultValue="admin" autoComplete="username" />
            </label>
            <label>
              {String(t('login.password'))}
              <input
                name="password"
                type="password"
                defaultValue="admin123"
                autoComplete="current-password"
              />
            </label>
            <button type="submit">{String(t('login.submit'))}</button>
          </form>
        </section>
      )}

      {phase === 'mustChangePassword' && (
        <section className="card">
          <h2>{t('changePassword.title')}</h2>
          <p className="muted small">
            {t('changePassword.user')}: {loggedInUser}
          </p>
          {pwdInfo ? <p className="msg-info">{pwdInfo}</p> : null}
          {pwdError ? <p className="msg-error">{pwdError}</p> : null}
          <form onSubmit={(e) => void submitChangePassword(e)} className="form">
            <label>
              {t('changePassword.current')}
              <input name="currentPassword" type="password" autoComplete="current-password" required />
            </label>
            <label>
              {t('changePassword.new')}
              <input name="newPassword" type="password" autoComplete="new-password" required minLength={8} />
            </label>
            <label>
              {t('changePassword.newRepeat')}
              <input name="newPassword2" type="password" autoComplete="new-password" required minLength={8} />
            </label>
            <button type="submit">{t('changePassword.submit')}</button>
            <button type="button" className="btn-secondary" onClick={() => void logout()}>
              {t('changePassword.cancel')}
            </button>
          </form>
        </section>
      )}

      {phase === 'inApp' && (
        <>
          <div className="card app-toolbar">
            <div className="app-toolbar-leading">
              <div className="app-toolbar-text">
                <strong>{loggedInUser}</strong>
                <span className="muted small"> · {t('toolbar.subtitle')}</span>
              </div>
              <UpdatesControls />
            </div>
            <button type="button" className="btn-secondary" onClick={() => void logout()}>
              {t('toolbar.logout')}
            </button>
          </div>

          <UpcomingObligationsPanel focusedClientId={focusedClientId} onPickClient={setFocusedClientId} />

          <ClientsPanel onClientFocus={setFocusedClientId} />

          <ObligationsPanel clientId={focusedClientId} />

          <DocumentsPanel clientId={focusedClientId} />

          <UsersAdminPanel currentUsername={loggedInUser} />

          <BackupPanel />

          <AuditLogsPanel />

          <details className="diag-details">
            <summary className="diag-summary muted small">{t('system.diagSummary')}</summary>
            <section className="card diag-card">
              <p className="prewrap" style={{ marginTop: 0 }}>
                {health}
              </p>
              <p className="muted small">
                {t('system.dbLocationLabel')} {dbPath}
              </p>
              {diagExtra ? <p className="prewrap muted small">{diagExtra}</p> : null}
            </section>
          </details>
        </>
      )}
    </main>
  );
}
