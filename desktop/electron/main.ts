import {
  app,
  BrowserWindow,
  Tray,
  Menu,
  nativeImage,
  globalShortcut,
  Notification,
  ipcMain,
  dialog,
  shell,
  screen,
  session as electronSession,
  type MenuItemConstructorOptions,
  type MessageBoxOptions,
  type Rectangle,
} from 'electron';
import path from 'path';
import fs from 'fs';
import os from 'os';
import log from 'electron-log/main';
import { autoUpdater } from 'electron-updater';
import {
  IpcChannels,
  RendererIpcChannels,
  type ClientImportResult,
  type ClientImportError,
  type SystemPingResult,
  type DbStatusResult,
  type SystemPathsResult,
  type FullBackupError,
  type FullBackupPeekError,
  type TryLoginResult,
  type TaxSqlFolderImportResult,
  type TaxSqlFolderImportProgress,
  type ClientsImportTaxSqlFolderPayload,
  type UsersAdminListResult,
  type UsersAdminCreateResult,
  type UsersAdminDeleteResult,
  type UsersAdminSetPasswordResult,
  type UpdatesCheckResult,
  type UpdatesAvailableHintPayload,
  type UpdatesDownloadProgressPayload,
  type UpdatesDownloadResult,
  type UpdatesGetStatusResult,
  type UpdatesQuitInstallResult,
} from '../shared/ipc';
import {
  ipcParse,
  AuditLogListPayloadSchema,
  ChangePasswordPayloadSchema,
  ClientDeletePayloadSchema,
  ClientExportPayloadSchema,
  ClientGetPayloadSchema,
  ClientListPayloadSchema,
  ClientSavePayloadSchema,
  ClientUpdatePayloadSchema,
  DocumentDeletePayloadSchema,
  DocumentGetPayloadSchema,
  DocumentImportPayloadSchema,
  DocumentListPayloadSchema,
  DocumentOpenPayloadSchema,
  DocumentUpdatePayloadSchema,
  ObligationCreatePayloadSchema,
  ObligationDeletePayloadSchema,
  ObligationGetPayloadSchema,
  ObligationListPayloadSchema,
  ObligationNotifyPayloadSchema,
  ObligationUpcomingPayloadSchema,
  ObligationUpdatePayloadSchema,
  TryLoginPayloadSchema,
  ClientsImportTaxSqlFolderPayloadSchema,
  UsersAdminCreatePayloadSchema,
  UsersAdminDeletePayloadSchema,
  UsersAdminSetPasswordPayloadSchema,
} from '../shared/ipc-schemas';
import * as ipcReject from './ipc-reject';
import {
  closeDatabase,
  getDatabaseFilePath,
  getDbStatus,
  openDatabase,
  tryLogin,
  changePassword,
} from './db/database';
import {
  sessionIsAdmin,
  usersAdminList,
  usersAdminCreate,
  usersAdminDelete,
  usersAdminSetPassword,
} from './db/users-admin';
import { clientsCreate, clientsDelete, clientsGet, clientsList, clientsUpdate } from './db/clients';
import {
  obligationsCreate,
  obligationsDelete,
  obligationsGet,
  obligationsList,
  obligationsUpdate,
  obligationsUpcoming,
} from './db/obligations';
import {
  documentsDeleteRow,
  documentsGet,
  documentsGetOpenableAbsolutePath,
  documentsList,
  documentsUpdateRow,
  getManagedDocumentsRoot,
} from './db/documents';
import { auditLogAppend, auditLogsList } from './db/audit';
import { documentsImportFromDialog } from './documents-import';
import { exportClientSnapshotJson, exportClientSnapshotZip } from './client-export';
import { importClientSnapshotInteractive } from './client-import';
import {
  exportFullBackupZip,
  formatFullBackupPeekSummaryForDialog,
  importFullBackupFromZip,
  peekFullBackupZip,
} from './full-backup';
import {
  getAuthenticatedUsername,
  getSessionUsername,
  isSessionAuthenticated,
  setSessionUsername,
} from './session';
import {
  sessionNotifyUpcomingOnLogin,
  resetUpcomingNotifySessionFlag,
  intervalNotifyUpcoming,
  triggerNotifyUpcoming,
} from './upcoming-notifications';
import {
  registerUpdatesSessionHooks,
  resetUpdatesSessionCheckFlag,
  sessionCheckUpdatesOnLogin,
} from './updates-notifications';
import { mergeTaxExportSqlFolder } from './tax-folder-import';

/** Ομογενοποιεί τον φάκελο Electron `userData` με τον εγκατεστημένο τίτλο «Kronos» (electron-builder). */
app.setName('Kronos');

const isDev = process.env.ELECTRON_DEV_MODE === '1' || process.env.NODE_ENV === 'development';

log.transports.file.level =
  process.env.KRONOS_DEBUG_LOG === '1' || process.env.DEBUG === 'kronos' ? 'debug' : 'info';
if (process.env.KRONOS_MIRROR_LOG_TO_CONSOLE === '1') {
  Object.assign(console, log.functions as unknown as typeof console);
}

/** Μία σταθερή θύρα dev (βλ. `npm run dev` — PORT) ώστε Next και Electron να συμφωνούν. */
function getDevWebPort(): string {
  const p = process.env.PORT?.trim();
  if (p && /^\d+$/.test(p)) return p;
  return '3000';
}

if (isDev) {
  try {
    const cacheDir = path.join(os.tmpdir(), `kronos-electron-cache-${process.pid}`);
    fs.mkdirSync(cacheDir, { recursive: true });
    app.commandLine.appendSwitch('disk-cache-dir', cacheDir);
  } catch {
    /* αν αποτύχει, μένει το προεπιλεγμένο της Chromium */
  }
}

let mainWindow: BrowserWindow | null = null;
let tray: Tray | null = null;

const WINDOW_STATE_FILE = 'window-state.json';

type StoredWindowBounds = {
  x: number;
  y: number;
  width: number;
  height: number;
  isMaximized?: boolean;
};

function boundsIntersectArea(b: Rectangle, area: Rectangle): boolean {
  return (
    b.x + b.width > area.x &&
    b.x < area.x + area.width &&
    b.y + b.height > area.y &&
    b.y < area.y + area.height
  );
}

/** Αν η θέση δεν ανήκει σε καθόλου οθόνη (π.χ. αλλαγή setup), το κεντράρει στην κύρια οθόνη. */
function clampBoundsToVisibleArea(bounds: Rectangle): Rectangle {
  const displays = screen.getAllDisplays();
  const intersectsAny = displays.some((d) => boundsIntersectArea(bounds, d.workArea));
  if (intersectsAny) return bounds;

  const wa = screen.getPrimaryDisplay().workArea;
  const w = Math.min(bounds.width, Math.max(400, wa.width - 48));
  const h = Math.min(bounds.height, Math.max(320, wa.height - 48));
  return {
    x: Math.round(wa.x + (wa.width - w) / 2),
    y: Math.round(wa.y + (wa.height - h) / 2),
    width: w,
    height: h,
  };
}

function readStoredWindowBounds(): StoredWindowBounds | null {
  const p = path.join(app.getPath('userData'), WINDOW_STATE_FILE);
  if (!fs.existsSync(p)) return null;
  try {
    const raw = JSON.parse(fs.readFileSync(p, 'utf8')) as StoredWindowBounds;
    if (
      typeof raw.width !== 'number' ||
      typeof raw.height !== 'number' ||
      typeof raw.x !== 'number' ||
      typeof raw.y !== 'number' ||
      !Number.isFinite(raw.width) ||
      !Number.isFinite(raw.height) ||
      !Number.isFinite(raw.x) ||
      !Number.isFinite(raw.y)
    ) {
      return null;
    }
    const width = Math.max(400, Math.min(8192, Math.round(raw.width)));
    const height = Math.max(320, Math.min(8192, Math.round(raw.height)));
    return {
      ...clampBoundsToVisibleArea({
        x: Math.round(raw.x),
        y: Math.round(raw.y),
        width,
        height,
      }),
      isMaximized: raw.isMaximized,
    };
  } catch {
    return null;
  }
}

function writeStoredWindowBounds(win: BrowserWindow): void {
  try {
    if (win.isDestroyed()) return;
    const maximized = win.isMaximized();
    const b = maximized ? win.getNormalBounds() : win.getBounds();
    const width = Math.max(400, Math.min(8192, Math.round(b.width)));
    const height = Math.max(320, Math.min(8192, Math.round(b.height)));
    const clamped = clampBoundsToVisibleArea({
      x: Math.round(b.x),
      y: Math.round(b.y),
      width,
      height,
    });
    const payload: StoredWindowBounds = { ...clamped, isMaximized: maximized };
    const filePath = path.join(app.getPath('userData'), WINDOW_STATE_FILE);
    fs.mkdirSync(path.dirname(filePath), { recursive: true });
    fs.writeFileSync(filePath, `${JSON.stringify(payload)}\n`, 'utf8');
  } catch {
    /* best-effort */
  }
}

/** Ενισχυμένο CSP σε αρχεία που φορτώνονται ως `file://` στην παραγωγική έκδοση. */
function installProductionCspHeaders(): void {
  if (isDev) return;
  const cspHeader = [
    "default-src 'none'",
    // Next static export (`output: 'export'`) εισάγει inline scripts (flight payload).
    // Χωρίς 'unsafe-inline' το Chromium μπλοκάρει τα script blocks → κενή / σπασμένη UI σε file://.
    "script-src 'self' file: 'unsafe-inline' blob:",
    "style-src 'self' 'unsafe-inline' file: data:",
    "img-src 'self' file: data:",
    "font-src 'self' file: data:",
    "connect-src 'none'",
    "base-uri 'none'",
    "form-action 'none'",
    'upgrade-insecure-requests',
  ].join('; ');
  electronSession.defaultSession.webRequest.onHeadersReceived((details, callback) => {
    if (!/^file:/i.test(details.url)) return callback({ responseHeaders: details.responseHeaders });
    const merged = { ...(details.responseHeaders ?? {}) };
    merged['Content-Security-Policy'] = [cspHeader];
    callback({ responseHeaders: merged });
  });
}

let autoUpdaterChannelsConfigured = false;
let autoUpdaterLoggingWired = false;

function wireAutoUpdaterLogging(): void {
  if (autoUpdaterLoggingWired) return;
  autoUpdaterLoggingWired = true;
  autoUpdater.on('checking-for-update', () => {
    log.info('[updates] checking for update…');
  });
  autoUpdater.on('update-available', (info) => {
    log.info('[updates] update available:', info?.version ?? 'unknown');
  });
  autoUpdater.on('update-not-available', (info) => {
    log.info('[updates] no update (remote:', info?.version ?? 'n/a', ')');
  });
  autoUpdater.on('error', (err) => {
    log.warn('[updates] error:', err instanceof Error ? err.message : String(err));
  });
  autoUpdater.on('update-downloaded', (info) => {
    log.info('[updates] downloaded, ready to install:', info?.version ?? 'unknown');
  });
}

function notifyRendererUpdatesDownloadProgress(payload: UpdatesDownloadProgressPayload): void {
  const w = mainWindow;
  if (!w || w.isDestroyed()) return;
  try {
    w.webContents.send(RendererIpcChannels.UpdatesDownloadProgress, payload);
  } catch {
    /* best-effort */
  }
}

function notifyRendererUpdatesAvailableHint(payload: UpdatesAvailableHintPayload): void {
  const w = mainWindow;
  if (!w || w.isDestroyed()) return;
  try {
    w.webContents.send(RendererIpcChannels.UpdatesAvailableHint, payload);
  } catch {
    /* best-effort */
  }
}

/** Αρχές `electron-updater` στην packaged έκδοση· χωρίς αυτόματο check στην εκκίνηση. */
function configureAutoUpdaterChannels(): boolean {
  if (autoUpdaterChannelsConfigured) {
    try {
      return autoUpdater.isUpdaterActive();
    } catch {
      return false;
    }
  }
  autoUpdaterChannelsConfigured = true;
  if (isDev || !app.isPackaged) return false;
  wireAutoUpdaterLogging();
  const baseUrl = process.env.KRONOS_UPDATE_BASE_URL?.trim();
  try {
    autoUpdater.autoDownload = false;
    autoUpdater.disableWebInstaller = true;
    autoUpdater.allowDowngrade = false;
    if (baseUrl) {
      autoUpdater.setFeedURL({ provider: 'generic', url: baseUrl });
      log.info('[updates] Generic feed:', baseUrl);
    } else {
      log.info(
        '[updates] Χρησιμοποιείται feed από GitHub Releases (electron-builder)· override με KRONOS_UPDATE_BASE_URL για static CDN.'
      );
    }
    return autoUpdater.isUpdaterActive();
  } catch (e) {
    log.warn('[updates] init failed:', e instanceof Error ? e.stack : String(e));
    return false;
  }
}

function stringifyReleaseNotes(n: unknown, maxLen: number): string | undefined {
  if (n == null || n === '') return undefined;
  let raw: string;
  if (typeof n === 'string') {
    raw = n;
  } else if (Array.isArray(n)) {
    raw = n
      .map((it) =>
        typeof it === 'object' && it !== null && 'note' in it
          ? String((it as { note?: string }).note ?? '')
          : String(it)
      )
      .filter(Boolean)
      .join('\n');
  } else {
    raw = JSON.stringify(n);
  }
  const single = raw.replace(/\s+/g, ' ').trim();
  if (!single) return undefined;
  return single.length <= maxLen ? single : `${single.slice(0, Math.max(0, maxLen - 1)).trim()}…`;
}

function updatesGetStatusInvoke(): UpdatesGetStatusResult {
  const currentVersion = app.getVersion();
  if (isDev || !app.isPackaged) {
    return { supported: false, active: false, currentVersion };
  }
  configureAutoUpdaterChannels();
  try {
    return { supported: true, active: autoUpdater.isUpdaterActive(), currentVersion };
  } catch {
    return { supported: true, active: false, currentVersion };
  }
}

async function updatesCheckInvoke(): Promise<UpdatesCheckResult> {
  if (isDev || !app.isPackaged) return { ok: false, reason: 'unsupported' };
  configureAutoUpdaterChannels();
  try {
    if (!autoUpdater.isUpdaterActive()) return { ok: false, reason: 'inactive' };
    const currentVersion = app.getVersion();
    const res = await autoUpdater.checkForUpdates();
    if (res === null) return { ok: false, reason: 'inactive' };
    const remoteRaw = typeof res.updateInfo?.version === 'string' ? res.updateInfo.version : null;
    if (!res.isUpdateAvailable) {
      return { ok: true, variant: 'up_to_date', currentVersion, remoteVersion: remoteRaw };
    }
    return {
      ok: true,
      variant: 'available',
      currentVersion,
      latestVersion: remoteRaw ?? currentVersion,
      releaseNotesSnippet: stringifyReleaseNotes(res.updateInfo?.releaseNotes, 2000),
    };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return { ok: false, reason: 'check_failed', message: msg };
  }
}

async function updatesDownloadInvoke(): Promise<UpdatesDownloadResult> {
  if (isDev || !app.isPackaged) return { ok: false, reason: 'unsupported' };
  configureAutoUpdaterChannels();
  try {
    if (!autoUpdater.isUpdaterActive()) return { ok: false, reason: 'inactive' };

    type UpdaterWithState = typeof autoUpdater & { updateInfoAndProvider?: unknown };
    const u = autoUpdater as UpdaterWithState;
    if (!u.updateInfoAndProvider) {
      return {
        ok: false,
        reason: 'no_update_info',
        message: 'Εκτελέστε πρώτα έλεγχο για ενημερώσεις πριν από τη λήψη.',
      };
    }

    const forward = (...args: unknown[]): void => {
      const info = args[0] as { percent?: unknown; transferred?: unknown; total?: unknown };
      const percent = typeof info?.percent === 'number' ? info.percent : null;
      notifyRendererUpdatesDownloadProgress({
        percent,
        transferred: typeof info.transferred === 'number' ? info.transferred : undefined,
        total: typeof info.total === 'number' ? info.total : undefined,
      });
    };

    autoUpdater.on('download-progress', forward);
    try {
      await autoUpdater.downloadUpdate();
      return { ok: true };
    } finally {
      autoUpdater.off('download-progress', forward);
    }
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    if (typeof msg === 'string' && msg.includes('Please check update first')) {
      return { ok: false, reason: 'no_update_info', message: msg };
    }
    return { ok: false, reason: 'download_failed', message: msg };
  }
}

function updatesQuitInstallInvoke(): UpdatesQuitInstallResult {
  if (isDev || !app.isPackaged) return { ok: false, reason: 'unsupported' };
  configureAutoUpdaterChannels();
  try {
    autoUpdater.quitAndInstall(false, true);
    return { ok: true };
  } catch (e) {
    return { ok: false, reason: 'failed', message: e instanceof Error ? e.message : String(e) };
  }
}

/** Ρύθμιση καναλιών ενημέρωσης (χωρίς αυτόματο check στην εκκίνηση της εφαρμογής). */
function setupElectronAutoUpdater(): void {
  configureAutoUpdaterChannels();
}

async function runMenuInteractiveUpdatesFlow(): Promise<void> {
  const parent =
    mainWindow !== null && !mainWindow.isDestroyed()
      ? mainWindow
      : undefined;

  const showMb = async (opts: Electron.MessageBoxOptions) => {
    if (parent !== undefined && !parent.isDestroyed()) {
      return dialog.showMessageBox(parent, opts);
    }
    return dialog.showMessageBox(opts);
  };

  const r = await updatesCheckInvoke();
  if (!r.ok) {
    let message: string;
    switch (r.reason) {
      case 'unsupported':
        message =
          'Ο έλεγχος διαθέσιμων ενημερώσεων είναι ενεργός μόνο στην εγκατεστημένη (packaged) εφαρμογή — όχι σε λειτουργία ανάπτυξης.';
        break;
      case 'inactive':
        message =
          'Ο μηχανισμός ενημέρωσης δεν είναι ενεργός (λείπει ή είναι ακατάλληλη ρύθμιση)· δες τα logs ή το `app-update.yml` στο build.';
        break;
      default:
        message = r.message ? `Ο έλεγχος απέτυχε: ${r.message}` : 'Ο έλεγχος διαθέσιμων ενημερώσεων δεν ολοκληρώθηκε.';
        break;
    }
    await showMb({
      type: 'warning',
      title: 'Kronos — ενημέρωση',
      message,
    });
    return;
  }

  if (r.variant === 'up_to_date') {
    await showMb({
      type: 'info',
      title: 'Kronos — ενημέρωση',
      message: `Έχετε την πιο πρόσφατη διαθέσιμη έκδοση (${r.remoteVersion ?? r.currentVersion}).`,
    });
    return;
  }

  const dl = await showMb({
    type: 'info',
    title: 'Νέα έκδοση διαθέσιμη',
    message: `Υπάρχει νέα έκδοση: ${r.latestVersion}.\nΤρέχουσα: ${r.currentVersion}.${r.releaseNotesSnippet ? `\n\nΣημειώσεις: ${r.releaseNotesSnippet.slice(0, 800)}${r.releaseNotesSnippet.length > 800 ? '…' : ''}` : ''}`,
    buttons: ['Λήψη τώρα', 'Κλείσιμο'],
    defaultId: 0,
    cancelId: 1,
  });

  if (dl.response !== 0) return;

  const down = await updatesDownloadInvoke();
  if (!down.ok) {
    await showMb({
      type: 'error',
      title: 'Λήψη ενημέρωσης',
      message: down.message ?? 'Η λήψη δεν ολοκληρώθηκε.',
    });
    return;
  }

  const qi = await showMb({
    type: 'question',
    title: 'Ολοκλήρωση ενημέρωσης',
    message: 'Η λήψη ολοκληρώθηκε. Ο installer θα τρέξει στην επόμενη επανεκκίνηση της εφαρμογής. Ξεκίνημα τώρα;',
    buttons: ['Εγκατάσταση και επανεκκίνηση', 'Αργότερα'],
    defaultId: 0,
    cancelId: 1,
  });
  if (qi.response !== 0) return;
  updatesQuitInstallInvoke();
}

function buildUpdatesMenuItem(): MenuItemConstructorOptions {
  return {
    label: 'Έλεγχος για ενημερώσεις…',
    enabled: app.isPackaged && !isDev,
    click: () => {
      void runMenuInteractiveUpdatesFlow();
    },
  };
}

/** PNG 512×512 από `desktop/build/icon.png` (dev + packaged μέσω extraResources). */
function resolveAppIconPath(): string | undefined {
  const candidates = [
    path.join(process.resourcesPath, 'icon.png'),
    path.join(__dirname, '..', '..', 'build', 'icon.png'),
    path.join(app.getAppPath(), 'build', 'icon.png'),
  ];
  for (const candidate of candidates) {
    if (fs.existsSync(candidate)) return candidate;
  }
  return undefined;
}

function loadAppIcon(): Electron.NativeImage | undefined {
  const iconPath = resolveAppIconPath();
  if (!iconPath) return undefined;
  const img = nativeImage.createFromPath(iconPath);
  return img.isEmpty() ? undefined : img;
}

function getLogFilePath(): string | undefined {
  try {
    const file = log.transports.file.getFile?.();
    const p = file && typeof file === 'object' && 'path' in file ? String((file as { path?: string }).path ?? '') : '';
    return p.trim() ? p : undefined;
  } catch {
    return undefined;
  }
}

async function runMenuOpenLogFile(): Promise<void> {
  const logPath = getLogFilePath();
  if (!logPath) {
    await dialog.showMessageBox({
      type: 'warning',
      title: 'Kronos — logs',
      message: 'Δεν εντοπίστηκε αρχείο καταγραφής (electron-log).',
    });
    return;
  }
  const err = await shell.openPath(logPath);
  if (err) {
    shell.showItemInFolder(logPath);
  }
}

function buildHelpLogsMenuItem(): MenuItemConstructorOptions {
  return {
    label: 'Άνοιγμα αρχείου καταγραφής…',
    click: () => {
      void runMenuOpenLogFile();
    },
  };
}

async function runMenuAboutKronos(): Promise<void> {
  const parent =
    mainWindow !== null && !mainWindow.isDestroyed() ? mainWindow : undefined;
  const showMb = async (opts: Electron.MessageBoxOptions) => {
    if (parent !== undefined && !parent.isDestroyed()) {
      return dialog.showMessageBox(parent, opts);
    }
    return dialog.showMessageBox(opts);
  };

  const status = updatesGetStatusInvoke();
  const updaterLine = !status.supported
    ? 'Λειτουργία ανάπτυξης — χωρίς δικτυακές ενημερώσεις.'
    : status.active
      ? 'Ο μηχανισμός ενημέρωσης είναι ενεργός.'
      : 'Ο μηχανισμός ενημέρωσης δεν είναι ενεργός (build χωρίς feed / app-update).';

  const userData = app.getPath('userData');
  const result = await showMb({
    type: 'info',
    title: 'Σχετικά με το Kronos',
    message: [
      'Kronos Desktop',
      `Έκδοση ${app.getVersion()}`,
      '',
      updaterLine,
      '',
      'Φάκελος δεδομένων (SQLite, logs):',
      userData,
    ].join('\n'),
    buttons: ['Άνοιγμα φακέλου δεδομένων', 'OK'],
    defaultId: 1,
    cancelId: 1,
  });

  if (result.response === 0) {
    const err = await shell.openPath(userData);
    if (err) {
      log.warn('[kronos] openPath userData failed:', err);
    }
  }
}

function createWindow(): void {
  const preload = path.join(__dirname, 'preload.js');
  if (!fs.existsSync(preload)) {
    log.error('[kronos] preload.js not found (window.kronos will never appear):', preload);
  } else if (isDev) {
    log.info('[kronos] preload ok:', preload);
  }

  const defaultW = 1200;
  const defaultH = 800;
  const stored = readStoredWindowBounds();
  const windowOpts = {
    width: stored?.width ?? defaultW,
    height: stored?.height ?? defaultH,
    ...(stored ? { x: stored.x, y: stored.y } : {}),
  };
  const shouldMaximizeFromState = Boolean(stored?.isMaximized);
  const appIcon = loadAppIcon();

  mainWindow = new BrowserWindow({
    ...windowOpts,
    show: false,
    ...(appIcon ? { icon: appIcon } : {}),
    webPreferences: {
      preload,
      contextIsolation: true,
      nodeIntegration: false,
      /**
       * Το preload bundle-εται (`scripts/bundle-preload.cjs` → ένα `.js`), ώστε με sandbox ενεργό να μη χρειάζεται extra `require` σε `./shared/ipc`.
       * Σε ανάπτυξη κρατάμε `sandbox: false` για αντοχή σε παλιές ρυθμίσεις / DevTools.
       */
      sandbox: !isDev,
    },
  });

  mainWindow.webContents.on('preload-error', (_event, preloadPath, err) => {
    log.error('[kronos] preload-error (window.kronos δεν θα υπάρχει):', preloadPath, err);
  });

  mainWindow.on('close', () => {
    const w = mainWindow;
    if (w && !w.isDestroyed()) {
      writeStoredWindowBounds(w);
    }
    mainWindow = null;
  });

  mainWindow.once('ready-to-show', () => {
    if (!mainWindow || mainWindow.isDestroyed()) return;
    if (shouldMaximizeFromState) {
      mainWindow.maximize();
    }
    mainWindow.show();
    mainWindow.focus();
    if (!isDev && Notification.isSupported()) {
      new Notification({ title: 'Kronos', body: 'Η εφαρμογή είναι έτοιμη (offline-first).' }).show();
    }
  });

  if (isDev) {
    const port = getDevWebPort();
    void mainWindow.loadURL(`http://127.0.0.1:${port}`);
    mainWindow.webContents.openDevTools({ mode: 'detach' });
  } else {
    const win = mainWindow;
    const indexHtml = path.join(app.getAppPath(), 'web', 'out', 'index.html');
    void win.loadFile(indexHtml).catch((err) => {
      log.error('[kronos] Failed to load renderer', err);
      void dialog.showErrorBox('Kronos', `Δεν φορτώθηκε η UI: ${String(err)}`);
      if (!win.isDestroyed()) {
        win.show();
        win.focus();
      }
    });
  }

  mainWindow.webContents.setWindowOpenHandler(({ url }) => {
    void shell.openExternal(url);
    return { action: 'deny' };
  });
}

function setupTray(): void {
  const appIcon = loadAppIcon();
  const img =
    appIcon ??
    nativeImage.createFromDataURL(
      'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=='
    );
  tray = new Tray(img.resize({ width: 16, height: 16 }));
  tray.setToolTip('Kronos');
  tray.setContextMenu(
    Menu.buildFromTemplate([
      {
        label: 'Άνοιγμα Kronos',
        click: () => {
          mainWindow?.show();
          mainWindow?.focus();
        },
      },
      { type: 'separator' },
      { label: 'Εισαγωγή snapshot πελάτη…', click: runMenuImportSnapshot },
      { label: 'Εισαγωγή από φάκελο Tax (SQL)…', click: runMenuTaxSqlFolderImport },
      { type: 'separator' },
      { label: 'Εξαγωγή πλήρους ZIP…', click: runMenuFullExport },
      { label: 'Προεπισκόπηση πλήρους ZIP…', click: runMenuFullPeek },
      { label: 'Επαναφορά από πλήρες ZIP…', click: runMenuFullImport },
      { type: 'separator' },
      buildUpdatesMenuItem(),
      { type: 'separator' },
      {
        label: 'Έξοδος',
        click: () => app.quit(),
      },
    ])
  );
  tray.on('click', () => {
    mainWindow?.show();
    mainWindow?.focus();
  });
}

function registerGlobalShortcuts(): void {
  const ok = globalShortcut.register('CommandOrControl+Shift+K', () => {
    if (mainWindow) {
      mainWindow.show();
      mainWindow.focus();
    }
  });
  if (!ok) {
    log.warn(
      '[kronos] Το Ctrl+Shift+K δεν καταχωρήθηκε (πιθανώς σε χρήση από άλλη εφαρμογή ή περιορισμός πρόσβασης στο σύστημα).'
    );
  }
}

function auditClientSnapshotImport(res: ClientImportResult): void {
  if (res.ok && typeof res.clientId === 'number') {
    auditLogAppend(
      getSessionUsername(),
      'client_import_snapshot',
      'Client',
      res.clientId,
      `obl=${String(res.obligationsImported)},docs=${String(res.documentsImported)},skipDocs=${String(res.documentsSkipped)}`
    );
  }
}

function notifyRendererClientsImport(res: ClientImportResult): void {
  if (!mainWindow || mainWindow.isDestroyed()) return;
  mainWindow.webContents.send(RendererIpcChannels.ClientsImportResult, res);
}

function taxSqlFolderRejectSession(): TaxSqlFolderImportResult {
  return {
    ok: false,
    dryRun: false,
    parties: 0,
    documentsInserted: 0,
    documentBlobFilesWritten: 0,
    obligationsDocuments: 0,
    obligationsCalendar: 0,
    parseWarnings: 0,
    wiped: false,
    error: 'session_required',
  };
}

function taxSqlFolderRejectedCancelled(): TaxSqlFolderImportResult {
  return {
    ok: false,
    dryRun: false,
    parties: 0,
    documentsInserted: 0,
    documentBlobFilesWritten: 0,
    obligationsDocuments: 0,
    obligationsCalendar: 0,
    parseWarnings: 0,
    wiped: false,
    error: 'cancelled',
  };
}

/** Μόνο σε επιτυχία — η React ανανεώνει τη λίστα (κυρίως για εισαγωγή από μενού). */
function notifyRendererTaxSqlFolderImportOk(res: TaxSqlFolderImportResult): void {
  if (!mainWindow || mainWindow.isDestroyed()) return;
  mainWindow.webContents.send(RendererIpcChannels.TaxSqlFolderImportResult, res);
}

function notifyRendererTaxSqlFolderImportProgress(p: TaxSqlFolderImportProgress): void {
  if (!mainWindow || mainWindow.isDestroyed()) return;
  mainWindow.webContents.send(RendererIpcChannels.TaxSqlFolderImportProgress, p);
}

function taxSqlFolderRejectInvalidPayload(): TaxSqlFolderImportResult {
  return {
    ok: false,
    dryRun: false,
    parties: 0,
    documentsInserted: 0,
    documentBlobFilesWritten: 0,
    obligationsDocuments: 0,
    obligationsCalendar: 0,
    parseWarnings: 0,
    wiped: false,
    error: 'invalid_payload',
  };
}

async function interactiveTaxSqlFolderImport(
  payload?: ClientsImportTaxSqlFolderPayload
): Promise<TaxSqlFolderImportResult> {
  if (!isSessionAuthenticated()) return taxSqlFolderRejectSession();

  const pickOpts = {
    title: 'Φάκελος εξαγωγής SQL Tax',
    properties: ['openDirectory' as const],
    buttonLabel: 'Επιλογή',
  };
  const picked =
    mainWindow && !mainWindow.isDestroyed()
      ? await dialog.showOpenDialog(mainWindow, pickOpts)
      : await dialog.showOpenDialog(pickOpts);
  if (picked.canceled || !picked.filePaths[0]) return taxSqlFolderRejectedCancelled();

  const taxFolder = picked.filePaths[0];
  const destDbPath = getDatabaseFilePath();
  const destDocsRoot = getManagedDocumentsRoot();

  const previewOnly = Boolean(payload?.previewOnly);
  const onProgress = (p: TaxSqlFolderImportProgress): void => notifyRendererTaxSqlFolderImportProgress(p);

  const preview = mergeTaxExportSqlFolder({
    taxFolder,
    destDbPath,
    destDocsRoot,
    dryRun: true,
    onProgress,
  });
  if (!preview.ok) return preview;

  if (previewOnly) return preview;

  const confirmDlg: MessageBoxOptions = {
    type: 'warning',
    title: 'Αντικατάσταση δεδομένων',
    message:
      'Θα διαγραφούν όλοι οι τοπικοί πελάτες, οι υποχρεώσεις και τα έγγραφα στη βάση Kronos, και θα αντικατασταθούν από τα αρχεία του Tax σε αυτόν τον φάκελο.\n\n' +
      `Προεπισκόπηση: ${String(preview.parties)} πελάτες · ~${String(
        preview.obligationsDocuments
      )} υποχρέωση εντύπων · ${String(preview.obligationsCalendar)} ραντεβού ημερολογίου.\n\nΣυνέχεια;`,
    buttons: ['Άκυρο', 'Εισαγωγή από Tax'],
    defaultId: 0,
    cancelId: 0,
  };
  const confirm =
    mainWindow && !mainWindow.isDestroyed()
      ? await dialog.showMessageBox(mainWindow, confirmDlg)
      : await dialog.showMessageBox(confirmDlg);
  if (confirm.response !== 1) return taxSqlFolderRejectedCancelled();

  const actor = getSessionUsername();

  closeDatabase();
  try {
    const res = mergeTaxExportSqlFolder({
      taxFolder,
      destDbPath,
      destDocsRoot,
      dryRun: false,
      onProgress,
    });
    if (res.ok) {
      auditLogAppend(actor || 'system', 'import_tax_sql_folder', 'Clients', null, taxFolder);
    }
    return res;
  } finally {
    openDatabase();
  }
}

function menuImportFailMessage(code: ClientImportError | undefined): string {
  switch (code) {
    case 'duplicate_afm':
      return 'Το ΑΦΜ υπάρχει ήδη — η εισαγωγή δεν προχώρησε.';
    case 'invalid_snapshot':
      return 'Μη έγκυρο snapshot Kronos.';
    case 'parse_failed':
      return 'Το περιεχόμενο δεν ανέγνω ή λείπει snapshot.json μέσα στο ZIP.';
    case 'read_failed':
      return 'Το αρχείο δεν διαβάστηκε ή το ZIP είναι προβληματικό.';
    case 'unsupported_file':
      return 'Επιλέξτε αρχείο .json ή .zip Kronos.';
    case 'invalid_obligation_tx':
      return 'Τα δεδομένα μιας υποχρέωσης δεν πέρασαν επικύρωση.';
    case 'session_required':
      return 'Απαιτείται σύνδεση.';
    default:
      return code ? `Η εισαγωγή απέτυχε (${code}).` : 'Η εισαγωγή απέτυχε.';
  }
}

function menuFullBackupFailMessage(code?: FullBackupError | FullBackupPeekError): string {
  switch (code) {
    case 'read_failed':
      return 'Το ZIP δεν ανοίγει ή είναι κατεστραμμένο.';
    case 'missing_db':
      return 'Δεν υπάρχει kronos.db ή taxsystem.db στη ρίζα του ZIP.';
    case 'not_sqlite':
      return 'Το αρχείο βάσης στο ZIP δεν είναι έγκυρο SQLite.';
    case 'zip_failed':
      return 'Η συμπίεση / εγγραφή ZIP απέτυχε.';
    case 'db_backup_failed':
      return 'Δεν ολοκληρώθηκε το υπόμνημα της βάσης (SQLite backup).';
    case 'restore_failed':
      return 'Η επαναφορά δεν ολοκληρώθηκε. Αν η εφαρμογή δεν ανοίγει τη βάση, επαναφέρετε χειροκίνητα από αντίγραφο.';
    case 'session_required':
      return 'Απαιτείται σύνδεση.';
    default:
      return code ? `Αποτυχία: ${code}` : 'Η λειτουργία απέτυχε.';
  }
}

/** Διαμοιραστές μεταξύ μενού γραμμής tray και πρόληψη διπλασιασμός λογικής κλικ. */

function showBoxParented(box: MessageBoxOptions): void {
  if (mainWindow && !mainWindow.isDestroyed()) void dialog.showMessageBox(mainWindow, box);
  else void dialog.showMessageBox(box);
}

/** Το μενού / tray πρέπει επίσης να σέβεται ενεργή σύνδεση. */
function ensureMainSessionForMenu(actionLabel: string): boolean {
  if (isSessionAuthenticated()) return true;
  showBoxParented({
    type: 'warning',
    title: 'Kronos — απαιτείται σύνδεση',
    message: `${actionLabel}: συνδεθείτε πρώτα μέσω της εφαρμογής.`,
  });
  mainWindow?.show();
  mainWindow?.focus();
  return false;
}

function notifyFullBackupExportSuccess(savedPath?: string): void {
  if (!Notification.isSupported()) return;
  try {
    const basename = savedPath ? path.basename(savedPath) : '';
    new Notification({
      title: 'Kronos',
      body: basename ? `Πλήρες backup αποθηκεύτηκε: ${basename}` : 'Η εξαγωγή πλήρους ZIP ολοκληρώθηκε.',
    }).show();
  } catch {
    /* π.χ. απενεργοποιημένες ειδοποιήσεις συστήματος */
  }
}

function runMenuImportSnapshot(): void {
  if (!ensureMainSessionForMenu('Εισαγωγή snapshot πελάτη')) return;
  void importClientSnapshotInteractive(mainWindow).then((res) => {
    auditClientSnapshotImport(res);
    if (res.ok) {
      notifyRendererClientsImport(res);
    }
    if (!res.ok && res.error !== 'cancelled') {
      showBoxParented({
        type: 'error',
        title: 'Εισαγωγή snapshot',
        message: menuImportFailMessage(res.error),
      });
    }
  });
}

function runMenuTaxSqlFolderImport(): void {
  if (!ensureMainSessionForMenu('Εισαγωγή από φάκελο Tax (SQL)')) return;
  void interactiveTaxSqlFolderImport().then((res) => {
    if (res.ok) notifyRendererTaxSqlFolderImportOk(res);
    if (!res.ok && res.error !== 'cancelled' && res.error !== 'session_required') {
      showBoxParented({
        type: 'error',
        title: 'Εισαγωγή Tax (SQL)',
        message: res.error ?? 'Αποτυχία εισαγωγής.',
      });
    } else if (res.ok) {
      showBoxParented({
        type: 'info',
        title: 'Εισαγωγή Tax (SQL)',
        message: `Ολοκληρώθηκε. Πελάτες: ${String(res.parties)} · υποχρέωση εντύπων: ${String(
          res.obligationsDocuments
        )} · ραντεβού: ${String(res.obligationsCalendar)} · έγγραφα (γραμμές): ${String(
          res.documentsInserted
        )} · αρχεία blob: ${String(res.documentBlobFilesWritten)}.`,
      });
    }
  });
}

function runMenuFullExport(): void {
  if (!ensureMainSessionForMenu('Εξαγωγή πλήρους ZIP')) return;
  void exportFullBackupZip(mainWindow).then((res) => {
    if (res.ok) {
      auditLogAppend(getSessionUsername(), 'backup_export_full', 'Backup', null, res.savedPath ?? '');
      notifyFullBackupExportSuccess(res.savedPath);
    } else if (res.error !== 'cancelled') {
      showBoxParented({
        type: 'error',
        title: 'Πλήρες backup',
        message: menuFullBackupFailMessage(res.error),
      });
    }
  });
}

function runMenuFullImport(): void {
  if (!ensureMainSessionForMenu('Επαναφορά από πλήρες ZIP')) return;
  void (async () => {
    const dlgOpts = {
      type: 'warning' as const,
      title: 'Επαναφορά πλήρους αντιγράφου',
      message:
        'Θα αντικατασταθούν οριστικά η τοπική βάση και όλα τα αποθηκευμένα έγγραφα. Θα αποσυνδεθείτε. Συνέχεια;',
      buttons: ['Άκυρο', 'Επαναφορά από ZIP'],
      defaultId: 0,
      cancelId: 0,
    };
    const confirm =
      mainWindow && !mainWindow.isDestroyed()
        ? await dialog.showMessageBox(mainWindow, dlgOpts)
        : await dialog.showMessageBox(dlgOpts);
    if (confirm.response !== 1) return;
    const actor = getSessionUsername();
    const r = await importFullBackupFromZip(mainWindow);
    if (r.ok) {
      auditLogAppend(actor || 'system', 'backup_import_full', 'Backup', null, null);
      setSessionUsername(null);
      resetUpcomingNotifySessionFlag();
    resetUpdatesSessionCheckFlag();
      mainWindow?.webContents.reload();
    } else if (r.error !== 'cancelled') {
      showBoxParented({
        type: 'error',
        title: 'Επαναφορά',
        message: menuFullBackupFailMessage(r.error),
      });
    }
  })();
}

function runMenuFullPeek(): void {
  if (!ensureMainSessionForMenu('Προεπισκόπηση πλήρους ZIP')) return;
  void peekFullBackupZip(mainWindow).then((r) => {
    if (!r.ok) {
      if (r.error === 'read_failed') {
        showBoxParented({
          type: 'error',
          title: 'Προεπισκόπηση ZIP',
          message: menuFullBackupFailMessage('read_failed'),
        });
      }
      return;
    }
    const s = r.summary;
    if (!s) return;
    showBoxParented({
      type: 'info',
      title: 'Προεπισκόπηση πλήρους ZIP backup',
      message:
        'Σύνοψη περιεχομένου αρχείου· δεν έγινε αλλαγή στη τοπική βάση ή στα έγγραφα σε αυτόν τον υπολογιστή.',
      detail: formatFullBackupPeekSummaryForDialog(s),
    });
  });
}

/** Μενubar (Windows/Linux + macOS)· εισαγωγή snapshot χωρίς κλικ στο React. */
function setupApplicationMenu(): void {
  const isDarwin = process.platform === 'darwin';

  const template: MenuItemConstructorOptions[] = [];
  if (isDarwin) {
    template.push({
      label: app.name,
      submenu: [{ role: 'about' }, { type: 'separator' }, { role: 'quit' }],
    });
  }

  template.push({
    label: 'Αρχείο',
    submenu: [
      { label: 'Εισαγωγή snapshot πελάτη…', click: runMenuImportSnapshot },
      { label: 'Εισαγωγή από φάκελο Tax (SQL)…', click: runMenuTaxSqlFolderImport },
      { type: 'separator' },
      { label: 'Εξαγωγή πλήρους ZIP…', click: runMenuFullExport },
      { label: 'Προεπισκόπηση πλήρους ZIP…', click: runMenuFullPeek },
      { label: 'Επαναφορά από πλήρες ZIP…', click: runMenuFullImport },
      ...(isDarwin
        ? []
        : ([{ type: 'separator' }, { role: 'quit', label: 'Έξοδος' }] as MenuItemConstructorOptions[])),
    ],
  });

  template.push({ role: 'editMenu', label: 'Επεξεργασία' });

  template.push({
    label: 'Βοήθεια',
    submenu: [
      {
        label: 'Σχετικά με το Kronos…',
        click: () => {
          void runMenuAboutKronos();
        },
      },
      buildHelpLogsMenuItem(),
      { type: 'separator' },
      buildUpdatesMenuItem(),
    ],
  });

  Menu.setApplicationMenu(Menu.buildFromTemplate(template));
}

function setupIpc(): void {
  ipcMain.handle(
    IpcChannels.SystemPing,
    (): SystemPingResult => ({
      ok: true,
      electron: process.versions.electron ?? '',
      node: process.versions.node ?? '',
      platform: process.platform,
    })
  );

  ipcMain.handle(IpcChannels.SystemGetVersion, () => app.getVersion());

  ipcMain.handle(
    IpcChannels.SystemGetPaths,
    (): SystemPathsResult => ({
      userData: app.getPath('userData'),
      dbFile: getDatabaseFilePath(),
      ...(getLogFilePath() ? { logFile: getLogFilePath() } : {}),
    })
  );

  ipcMain.handle(IpcChannels.DbGetStatus, (): DbStatusResult => {
    try {
      openDatabase();
      const s = getDbStatus();
      return { ok: true, path: s.path, wal: s.wal, fk: s.fk, migrationCount: s.migrationCount };
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      return { ok: false, path: '', wal: '', fk: 0, migrationCount: 0, error: msg };
    }
  });

  ipcMain.handle(IpcChannels.AuthTryLogin, (_evt, raw): TryLoginResult => {
    const r = TryLoginPayloadSchema.safeParse(raw);
    if (!r.success) return { success: false, reason: 'invalid' };
    const username = r.data.username;
    const password = r.data.password;
    const trimmed = username.trim();
    const loginResult = tryLogin(username, password);
    if (loginResult.success) {
      setSessionUsername(trimmed);
      auditLogAppend(trimmed || 'anonymous', 'login_ok', 'Session', null, null);
      sessionNotifyUpcomingOnLogin();
      sessionCheckUpdatesOnLogin();
    } else if (trimmed) {
      auditLogAppend(trimmed, 'login_failed', 'Auth', null, `reason=${loginResult.reason}`);
    }
    return loginResult;
  });

  ipcMain.handle(IpcChannels.AuthChangePassword, (_evt, raw) => {
    const p = ipcParse(ChangePasswordPayloadSchema, raw, 'none');
    if (!p) return { ok: false as const, reason: 'invalid' as const };
    if (!isSessionAuthenticated()) return { ok: false as const, reason: 'session_required' as const };
    const sessionUser = (getAuthenticatedUsername() ?? '').trim();
    if (p.username.trim() !== sessionUser)
      return { ok: false as const, reason: 'username_mismatch' as const };
    const result = changePassword(p.username, p.currentPassword, p.newPassword);
    if (result.ok) {
      const actor = sessionUser || getSessionUsername();
      auditLogAppend(actor, 'password_changed', 'User', null, null);
      sessionCheckUpdatesOnLogin();
    }
    return result;
  });

  ipcMain.handle(IpcChannels.AuthLogout, () => {
    auditLogAppend(getSessionUsername(), 'logout', 'Session', null, null);
    resetUpcomingNotifySessionFlag();
    resetUpdatesSessionCheckFlag();
    setSessionUsername(null);
    return { ok: true as const };
  });

  ipcMain.handle(IpcChannels.UsersAdminList, (): UsersAdminListResult => {
    if (!isSessionAuthenticated()) return { ok: false, error: 'session_required' };
    const sess = getAuthenticatedUsername();
    if (!sessionIsAdmin(sess)) return { ok: false, error: 'forbidden' };
    return usersAdminList();
  });

  ipcMain.handle(IpcChannels.UsersAdminCreate, (_evt, raw): UsersAdminCreateResult => {
    if (!isSessionAuthenticated()) return { ok: false, error: 'session_required' };
    if (!sessionIsAdmin(getAuthenticatedUsername())) return { ok: false, error: 'forbidden' };
    const p = ipcParse(UsersAdminCreatePayloadSchema, raw, 'none');
    if (!p) return { ok: false, error: 'invalid' };
    const r = usersAdminCreate({
      username: p.username,
      password: p.password,
      role: p.role ?? 'accountant',
    });
    if (r.ok && typeof r.id === 'number') {
      auditLogAppend(getSessionUsername(), 'users_admin_create', 'User', r.id, p.username.trim());
    }
    return r;
  });

  ipcMain.handle(IpcChannels.UsersAdminDelete, (_evt, raw): UsersAdminDeleteResult => {
    if (!isSessionAuthenticated()) return { ok: false, error: 'session_required' };
    const sess = getAuthenticatedUsername();
    if (!sessionIsAdmin(sess)) return { ok: false, error: 'forbidden' };
    const p = ipcParse(UsersAdminDeletePayloadSchema, raw, 'none');
    if (!p) return { ok: false, error: 'invalid' };
    const r = usersAdminDelete(sess ?? '', p);
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'users_admin_delete', 'User', p.id, null);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.UsersAdminSetPassword, (_evt, raw): UsersAdminSetPasswordResult => {
    if (!isSessionAuthenticated()) return { ok: false, error: 'session_required' };
    if (!sessionIsAdmin(getAuthenticatedUsername())) return { ok: false, error: 'forbidden' };
    const p = ipcParse(UsersAdminSetPasswordPayloadSchema, raw, 'none');
    if (!p) return { ok: false, error: 'invalid' };
    const r = usersAdminSetPassword({
      userId: p.userId,
      newPassword: p.newPassword,
      mustChangePassword: Boolean(p.mustChangePassword),
    });
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'users_admin_set_password', 'User', p.userId, null);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.ClientsList, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.clientListUnauthorized();
    const p = ipcParse(ClientListPayloadSchema, raw);
    if (!p) return ipcReject.clientListInvalid();
    return clientsList(p);
  });

  ipcMain.handle(IpcChannels.ClientsGet, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.clientGetUnauthorized();
    const p = ipcParse(ClientGetPayloadSchema, raw, 'none');
    if (!p) return ipcReject.clientGetInvalid();
    return clientsGet(p.id);
  });

  ipcMain.handle(IpcChannels.ClientsExport, (_evt, raw) => {
    if (!isSessionAuthenticated()) {
      return Promise.resolve({ ok: false as const, error: 'session_required' as const });
    }
    const p = ipcParse(ClientExportPayloadSchema, raw, 'none');
    if (!p) return Promise.resolve({ ok: false as const, error: 'invalid' as const });
    const id = p.clientId;
    return exportClientSnapshotJson(mainWindow, id).then((res) => {
      if (res.ok) {
        auditLogAppend(getSessionUsername(), 'client_export_json', 'Client', id, res.savedPath ?? '');
      }
      return res;
    });
  });

  ipcMain.handle(IpcChannels.ClientsExportZip, (_evt, raw) => {
    if (!isSessionAuthenticated()) {
      return Promise.resolve({ ok: false as const, error: 'session_required' as const });
    }
    const p = ipcParse(ClientExportPayloadSchema, raw, 'none');
    if (!p) return Promise.resolve({ ok: false as const, error: 'invalid' as const });
    const id = p.clientId;
    return exportClientSnapshotZip(mainWindow, id).then((res) => {
      if (res.ok) {
        auditLogAppend(getSessionUsername(), 'client_export_zip', 'Client', id, res.savedPath ?? '');
      }
      return res;
    });
  });

  ipcMain.handle(IpcChannels.ClientsImport, async () => {
    if (!isSessionAuthenticated()) return ipcReject.clientImportUnauthorized();
    const res = await importClientSnapshotInteractive(mainWindow);
    auditClientSnapshotImport(res);
    return res;
  });

  ipcMain.handle(IpcChannels.ClientsImportTaxSqlFolder, (_evt, raw) => {
    if (!isSessionAuthenticated()) return Promise.resolve(taxSqlFolderRejectSession());
    const parsed = ipcParse(ClientsImportTaxSqlFolderPayloadSchema, raw);
    if (!parsed) return Promise.resolve(taxSqlFolderRejectInvalidPayload());
    return interactiveTaxSqlFolderImport(parsed);
  });

  ipcMain.handle(IpcChannels.BackupFullExport, async () => {
    if (!isSessionAuthenticated()) return ipcReject.fullBackupUnauthorized();
    const r = await exportFullBackupZip(mainWindow);
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'backup_export_full', 'Backup', null, r.savedPath ?? '');
      notifyFullBackupExportSuccess(r.savedPath);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.BackupFullImport, async () => {
    if (!isSessionAuthenticated()) return ipcReject.fullBackupUnauthorized();
    const actor = getSessionUsername();
    const r = await importFullBackupFromZip(mainWindow);
    if (r.ok) {
      auditLogAppend(actor || 'system', 'backup_import_full', 'Backup', null, null);
      setSessionUsername(null);
      resetUpcomingNotifySessionFlag();
    resetUpdatesSessionCheckFlag();
      mainWindow?.webContents.reload();
    }
    return r;
  });

  ipcMain.handle(IpcChannels.BackupFullPeek, async () => {
    if (!isSessionAuthenticated()) return ipcReject.fullBackupPeekUnauthorized();
    return peekFullBackupZip(mainWindow);
  });

  ipcMain.handle(IpcChannels.AuditLogsList, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.auditListUnauthorized();
    const p = ipcParse(AuditLogListPayloadSchema, raw);
    if (!p) return { ok: false as const, rows: [], total: 0 as const, error: 'invalid' as const };
    return auditLogsList(p);
  });

  ipcMain.handle(IpcChannels.ObligationsUpcoming, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.obligationsUpcomingUnauthorized();
    const p = ipcParse(ObligationUpcomingPayloadSchema, raw);
    if (!p) return { ok: false as const, rows: [], error: 'invalid' as const };
    return obligationsUpcoming(p);
  });

  ipcMain.handle(IpcChannels.ObligationsNotify, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.obligationsNotifyUnauthorized();
    const p = ipcParse(ObligationNotifyPayloadSchema, raw);
    if (!p)
      return { ok: false as const, count: 0 as const, shown: false as const, reason: 'invalid' as const };
    return triggerNotifyUpcoming(p);
  });

  ipcMain.handle(IpcChannels.ClientsCreate, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.clientCreateUnauthorized();
    const p = ipcParse(ClientSavePayloadSchema, raw);
    if (!p || !p.Name.trim() || !p.AFM.trim()) {
      return { ok: false as const, error: 'invalid' as const };
    }
    const r = clientsCreate(p);
    if (r.ok && typeof r.id === 'number') {
      auditLogAppend(getSessionUsername(), 'create', 'Client', r.id, `afm=${p.AFM.trim()}`);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.ClientsUpdate, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.clientMutationUnauthorized();
    const p = ipcParse(ClientUpdatePayloadSchema, raw, 'none');
    if (!p || !p.Name.trim() || !p.AFM.trim()) {
      return { ok: false as const, error: 'invalid' as const };
    }
    const { id, ...data } = p;
    const r = clientsUpdate(id, data);
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'update', 'Client', id, null);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.ClientsDelete, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.clientMutationUnauthorized();
    const p = ipcParse(ClientDeletePayloadSchema, raw, 'none');
    if (!p) return { ok: false as const, error: 'invalid' as const };
    const r = clientsDelete(p.id);
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'delete', 'Client', p.id, null);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.ObligationsList, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.obligationsListUnauthorized();
    const p = ipcParse(ObligationListPayloadSchema, raw);
    if (!p) return { ok: false as const, rows: [], total: 0 as const, error: 'invalid' as const };
    return obligationsList(p);
  });

  ipcMain.handle(IpcChannels.ObligationsGet, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.obligationsGetUnauthorized();
    const p = ipcParse(ObligationGetPayloadSchema, raw, 'none');
    if (!p) return { ok: false as const, error: 'invalid' as const };
    return obligationsGet(p.id);
  });

  ipcMain.handle(IpcChannels.ObligationsCreate, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.obligationCreateUnauthorized();
    const p = ipcParse(ObligationCreatePayloadSchema, raw);
    if (!p) return { ok: false as const, error: 'invalid' as const };
    const cid = p.clientId;
    const { clientId: _c, ...data } = p;
    void _c;
    const r = obligationsCreate(cid, data);
    if (r.ok && typeof r.id === 'number') {
      auditLogAppend(getSessionUsername(), 'create', 'Obligation', r.id, `clientId=${cid}`);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.ObligationsUpdate, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.obligationMutationUnauthorized();
    const p = ipcParse(ObligationUpdatePayloadSchema, raw);
    if (!p || !p.Title.trim() || !p.DueDate.trim()) {
      return { ok: false as const, error: 'invalid' as const };
    }
    const { id: obligationId, ...data } = p;
    const r = obligationsUpdate(obligationId, data);
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'update', 'Obligation', obligationId, null);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.ObligationsDelete, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.obligationMutationUnauthorized();
    const p = ipcParse(ObligationDeletePayloadSchema, raw, 'none');
    if (!p) return { ok: false as const, error: 'invalid' as const };
    const r = obligationsDelete(p.id);
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'delete', 'Obligation', p.id, null);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.DocumentsList, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.documentsListUnauthorized();
    const p = ipcParse(DocumentListPayloadSchema, raw);
    if (!p) return { ok: false as const, rows: [], total: 0 as const, error: 'invalid' as const };
    return documentsList(p);
  });

  ipcMain.handle(IpcChannels.DocumentsGet, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.documentsGetUnauthorized();
    const p = ipcParse(DocumentGetPayloadSchema, raw, 'none');
    if (!p) return { ok: false as const, error: 'invalid' as const };
    return documentsGet(p.id);
  });

  ipcMain.handle(IpcChannels.DocumentsImport, async (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.documentImportUnauthorized();
    const p = ipcParse(DocumentImportPayloadSchema, raw);
    if (!p) return { ok: false as const, error: 'invalid' as const };
    const cid = p.clientId;
    const r = await documentsImportFromDialog(mainWindow, cid, p.description);
    if (r.ok && typeof r.id === 'number') {
      auditLogAppend(getSessionUsername(), 'import', 'Document', r.id, `clientId=${cid}`);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.DocumentsUpdate, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.documentMutationUnauthorized();
    const p = ipcParse(DocumentUpdatePayloadSchema, raw);
    if (!p || !p.fileName.trim()) {
      return { ok: false as const, error: 'invalid' as const };
    }
    const r = documentsUpdateRow(p.id, p.fileName, p.description ?? null);
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'update', 'Document', p.id, null);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.DocumentsDelete, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.documentMutationUnauthorized();
    const p = ipcParse(DocumentDeletePayloadSchema, raw, 'none');
    if (!p) return { ok: false as const, error: 'invalid' as const };
    const r = documentsDeleteRow(p.id);
    if (r.ok) {
      auditLogAppend(getSessionUsername(), 'delete', 'Document', p.id, null);
    }
    return r;
  });

  ipcMain.handle(IpcChannels.DocumentsOpen, async (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.documentOpenUnauthorized();
    const p = ipcParse(DocumentOpenPayloadSchema, raw, 'none');
    if (!p) return { ok: false as const, error: 'invalid' as const };
    const id = p.id;
    const r = documentsGetOpenableAbsolutePath(id);
    if (!r.ok) {
      return { ok: false as const, error: r.error };
    }
    const shellErr = await shell.openPath(r.path);
    if (shellErr) {
      return { ok: false as const, error: 'open_failed' as const };
    }
    return { ok: true as const };
  });

  ipcMain.handle(IpcChannels.DocumentsReveal, (_evt, raw) => {
    if (!isSessionAuthenticated()) return ipcReject.documentOpenUnauthorized();
    const p = ipcParse(DocumentOpenPayloadSchema, raw, 'none');
    if (!p) return { ok: false as const, error: 'invalid' as const };
    const id = p.id;
    const r = documentsGetOpenableAbsolutePath(id);
    if (!r.ok) {
      return { ok: false as const, error: r.error };
    }
    shell.showItemInFolder(r.path);
    return { ok: true as const };
  });

  ipcMain.handle(IpcChannels.UpdatesCheck, () => updatesCheckInvoke());
  ipcMain.handle(IpcChannels.UpdatesGetStatus, () => updatesGetStatusInvoke());
  ipcMain.handle(IpcChannels.UpdatesDownload, () => updatesDownloadInvoke());
  ipcMain.handle(IpcChannels.UpdatesQuitInstall, () => updatesQuitInstallInvoke());
}

app.whenReady().then(() => {
  if (process.platform === 'win32') {
    app.setAppUserModelId('io.kronos.desktop');
  }

  try {
    openDatabase();
  } catch (e) {
    const msg = e instanceof Error ? `${e.message}\n${e.stack ?? ''}` : String(e);
    log.error('[kronos-db] Startup:', msg);
    void dialog.showErrorBox(
      'Kronos — βάση δεδομένων',
      `Δεν ξεκίνησε η SQLite (better-sqlite3 ή migrations).\n\n${e instanceof Error ? e.message : String(e)}`
    );
  }

  setupIpc();

  registerUpdatesSessionHooks(updatesCheckInvoke, notifyRendererUpdatesAvailableHint);

  installProductionCspHeaders();
  setupElectronAutoUpdater();

  setupApplicationMenu();

  setupTray();

  createWindow();

  registerGlobalShortcuts();

  setInterval(
    () => {
      intervalNotifyUpcoming();
    },
    4 * 60 * 60 * 1000
  );

  app.on('activate', () => {
    if (BrowserWindow.getAllWindows().length === 0) createWindow();
    else mainWindow?.show();
  });
});

app.on('window-all-closed', () => {
  globalShortcut.unregisterAll();
  if (process.platform !== 'darwin') {
    app.quit();
  }
});

app.on('before-quit', () => {
  globalShortcut.unregisterAll();
});
