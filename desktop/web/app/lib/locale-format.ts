import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';

/** Τοπικό BCP47 για Intl βάσει γλώσσας UI (Ελλάδα / UK ημερολόγιο για en). */
export function resolveBcp47(lng?: string): string {
  const l = (lng ?? 'el').toLowerCase();
  return l.startsWith('en') ? 'en-GB' : 'el-GR';
}

/**
 * Εμφανίζει ημερομηνία YYYY-MM-DD (ή ISO που ξεκινά με αυτή) σε εκτύπωση τοπικά.
 * Οι τιμές «ημερομηνίας μόνο» ερμηνεύονται ως μέρα UTC ώστε να μην ολισθεί η ημέρα.
 */
export function formatCalendarDate(isoLike: string, lng?: string): string {
  const s = isoLike.trim();
  const ymdMatch = /^(\d{4})-(\d{2})-(\d{2})/.exec(s);
  if (!ymdMatch) return s.slice(0, Math.min(s.length, 10));
  const y = Number(ymdMatch[1]);
  const mo = Number(ymdMatch[2]);
  const d = Number(ymdMatch[3]);
  if (Number.isNaN(y) || Number.isNaN(mo) || Number.isNaN(d) || mo < 1 || mo > 12 || d < 1 || d > 31) {
    return s.slice(0, Math.min(s.length, 10));
  }
  const utc = Date.UTC(y, mo - 1, d);
  return new Intl.DateTimeFormat(resolveBcp47(lng), {
    dateStyle: 'short',
    timeZone: 'UTC',
  }).format(new Date(utc));
}

/** ISO timestamp (με ή χωρίς Z) ή παρόμοιο — εμφάνιση με ημερομηνία + ώρα τοπικά. */
export function formatLocalDateTime(isoLike: string, lng?: string): string {
  const d = new Date(isoLike.trim());
  if (Number.isNaN(d.getTime())) {
    return isoLike.replace('T', ' ').slice(0, 19);
  }
  return new Intl.DateTimeFormat(resolveBcp47(lng), {
    dateStyle: 'short',
    timeStyle: 'short',
  }).format(d);
}

/** Διαχωρηστής χιλιάδων κ.λπ. για ακεραίους. */
export function formatInteger(value: number, lng?: string): string {
  return new Intl.NumberFormat(resolveBcp47(lng), { maximumFractionDigits: 0 }).format(value);
}

/**
 * Προσεγγιστικό μέγεθος σε Ομάδα Τριακονταδικά (IEC: KiB, MiB), με αριθμούς σύμφωνα με το τοπικό.
 */
export function formatApproxBytesIEC(bytes: number, lng?: string): string {
  if (!Number.isFinite(bytes) || bytes < 0) return '\u2014';

  const loc = resolveBcp47(lng);
  const decimals0 = new Intl.NumberFormat(loc, {
    minimumFractionDigits: 0,
    maximumFractionDigits: 0,
  });
  const decimals1 = new Intl.NumberFormat(loc, {
    minimumFractionDigits: 1,
    maximumFractionDigits: 1,
  });
  const decimals2 = new Intl.NumberFormat(loc, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  });

  if (bytes < 1024) return `${decimals0.format(bytes)} B`;
  if (bytes < 1024 * 1024) return `${decimals1.format(bytes / 1024)} KiB`;
  if (bytes < 1024 * 1024 * 1024) return `${decimals1.format(bytes / (1024 * 1024))} MiB`;
  return `${decimals2.format(bytes / (1024 * 1024 * 1024))} GiB`;
}

export function useLocaleFormatters() {
  const { i18n } = useTranslation('common');
  const lng = i18n.resolvedLanguage ?? i18n.language;

  return useMemo(
    () => ({
      lng,
      formatCalendarDate: (s: string) => formatCalendarDate(s, lng),
      formatLocalDateTime: (s: string) => formatLocalDateTime(s, lng),
      formatApproxBytesIEC: (b: number) => formatApproxBytesIEC(b, lng),
      formatInteger: (value: number) => formatInteger(value, lng),
    }),
    [lng]
  );
}
