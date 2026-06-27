import { Notification, app } from 'electron';
import log from 'electron-log';
import type { UpdatesAvailableHintPayload, UpdatesCheckResult } from '../shared/ipc';

const isDev = process.env.NODE_ENV === 'development' || process.env.ELECTRON_DEV_MODE === '1';

let checkedThisLoginSession = false;

type CheckFn = () => Promise<UpdatesCheckResult>;
type NotifyRendererFn = (payload: UpdatesAvailableHintPayload) => void;

let checkFn: CheckFn | null = null;
let notifyRendererFn: NotifyRendererFn | null = null;

export function registerUpdatesSessionHooks(check: CheckFn, notifyRenderer: NotifyRendererFn): void {
  checkFn = check;
  notifyRendererFn = notifyRenderer;
}

export function resetUpdatesSessionCheckFlag(): void {
  checkedThisLoginSession = false;
}

/** Μετά επιτυχημένο login· ένας έλεγχος ανά «συνεδρία σύνδεσης» (μέχρι logout). Χωρίς auto-download. */
export function sessionCheckUpdatesOnLogin(): void {
  if (checkedThisLoginSession || isDev || !app.isPackaged || !checkFn) return;
  checkedThisLoginSession = true;

  void (async (): Promise<void> => {
    try {
      const r = await checkFn!();
      if (!r.ok || r.variant !== 'available') return;

      const hint: UpdatesAvailableHintPayload = {
        currentVersion: r.currentVersion,
        latestVersion: r.latestVersion,
        ...(typeof r.releaseNotesSnippet === 'string'
          ? { releaseNotesSnippet: r.releaseNotesSnippet }
          : {}),
      };

      notifyRendererFn?.(hint);

      if (!Notification.isSupported()) return;

      const body = `Νέα έκδοση ${r.latestVersion} (έχετε ${r.currentVersion}). Χρησιμοποιήστε «Έλεγχος ενημερώσεων» στη γραμμή εργασίας.`;
      try {
        new Notification({ title: 'Kronos — ενημέρωση', body }).show();
      } catch (e) {
        log.warn('[updates] notification failed:', e instanceof Error ? e.message : String(e));
      }
    } catch (e) {
      log.warn('[updates] session check failed:', e instanceof Error ? e.message : String(e));
    }
  })();
}
