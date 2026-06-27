import { Notification } from 'electron';
import { obligationsUpcoming } from './db/obligations';
import type { ObligationNotifyPayload, ObligationNotifyResult } from '../shared/ipc';

const COOLDOWN_MS = 3 * 60 * 60 * 1000;

let lastNotifyAt = 0;
let notifiedThisSession = false;

function runNotify(options: ObligationNotifyPayload): ObligationNotifyResult {
  if (!Notification.isSupported()) {
    return { ok: false, count: 0, shown: false, reason: 'not_supported' };
  }

  const force = options.force === true;
  const now = Date.now();
  if (!force && now - lastNotifyAt < COOLDOWN_MS) {
    return { ok: true, count: 0, shown: false, reason: 'cooldown' };
  }

  const withinRaw = Number(options.withinDays);
  const withinDays = Number.isFinite(withinRaw) ? Math.min(Math.max(Math.floor(withinRaw), 1), 90) : 7;

  const clientFilter = options.clientId === undefined ? null : (options.clientId ?? null);

  const r = obligationsUpcoming({
    clientId: clientFilter,
    withinDays,
  });

  if (!r.ok) {
    return { ok: false, count: 0, shown: false, reason: r.error ?? 'query_failed' };
  }

  const count = r.rows.length;
  if (count === 0) {
    return { ok: true, count: 0, shown: false, reason: 'empty' };
  }

  lastNotifyAt = now;

  let body: string;
  if (count === 1) {
    const row = r.rows[0];
    body = `${row.Title} · ${row.ClientName} (${row.ClientAFM}). Λήξη: ${row.DueDate.slice(0, 10)}`;
  } else {
    body = `${String(count)} υποχρεώσεις με λήξη εντός ${String(withinDays)} ημερών. Άνοιξε το Kronos για τη λίστα.`;
  }

  try {
    new Notification({
      title: 'Kronos — προσεχείς υποχρεώσεις',
      body,
    }).show();
  } catch {
    return { ok: false, count, shown: false, reason: 'show_failed' };
  }

  return { ok: true, count, shown: true };
}

/** Μετά επιτυχημένη σύνδεση: μία προσπάθεια ανά συνεδρία (όλα τα ενεργά λογιστήρια, 7 ημέρες). */
export function sessionNotifyUpcomingOnLogin(): void {
  if (notifiedThisSession) return;
  const r = runNotify({ force: true, withinDays: 7, clientId: null });
  if (r.shown) {
    notifiedThisSession = true;
  }
}

export function resetUpcomingNotifySessionFlag(): void {
  notifiedThisSession = false;
}

/** Περιοδική ειδοποίηση (σεβασμός cooldown) — όλοι οι πελάτες, 7 ημέρες. */
export function intervalNotifyUpcoming(): ObligationNotifyResult {
  return runNotify({ force: false, withinDays: 7, clientId: null });
}

/** Χειροκίνητα από UI · παρακάμπτει cooldown. */
export function triggerNotifyUpcoming(payload: ObligationNotifyPayload): ObligationNotifyResult {
  return runNotify({
    force: true,
    withinDays: payload.withinDays,
    clientId: payload.clientId,
  });
}
