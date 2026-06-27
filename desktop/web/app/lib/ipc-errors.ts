/**
 * Αντιστοίχιση κοινών κωδικών αποτελέσματος IPC σε κείμενα για το renderer.
 */

/** Το ίδιο string που χρησιμοποιούν τα `ipc-reject` helpers στη main διαδικασία. */
export const IPC_SESSION_REQUIRED = 'session_required' as const;

export type IpcTranslate = (key: string) => string;

/** Όταν το αντικείμενο αποτελέσματος έχει `.error === 'session_required'`. */
export function ipcFieldErrorMessage(
  code: string | undefined,
  mapKnown: (code: string | undefined) => string,
  t: IpcTranslate
): string {
  if (code === IPC_SESSION_REQUIRED) {
    return t('ipc.session_required');
  }
  return mapKnown(code);
}

/** Όταν το αντικείμενο έχει `.reason` (π.χ. obligationsNotify). */
export function ipcReasonMessage(
  reason: string | undefined,
  mapKnown: (reason: string | undefined) => string,
  t: IpcTranslate
): string {
  if (reason === IPC_SESSION_REQUIRED) {
    return t('ipc.session_required');
  }
  return mapKnown(reason);
}

/** Για `catch`: αν το πρόθημα επέλεξε ρίξει μήνυμα που είναι μόνο ο κώδικας συνεδρίας. */
export function ipcThrownUserMessage(raw: unknown, t: IpcTranslate): string {
  const msg = raw instanceof Error ? raw.message.trim() : String(raw);
  if (msg === IPC_SESSION_REQUIRED) {
    return t('ipc.session_required');
  }
  return msg;
}
