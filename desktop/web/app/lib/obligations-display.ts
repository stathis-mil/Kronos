import type { TFunction } from 'i18next';

type CommonT = TFunction<'common', undefined>;

export type ObligationCategorySlug = 'vat' | 'payroll' | 'enfia' | 'income_tax' | 'insurance' | 'other';

/** Γνωστές ετικέτες (ελληνικά value της εφαρμογής ή αγγλικά από εισαγωγές) → κλειδί i18n κάτω από `obligations.cats`. */
const CATEGORY_SLUG_BY_LABEL: Record<string, ObligationCategorySlug> = {
  // Ελληνικά — τιμές που αποθηκεύει το UI (`<option value>`)
  ΦΠΑ: 'vat',
  Μισθοδοσία: 'payroll',
  ΕΝΦΙΑ: 'enfia',
  'Φόρος εισοδήματος': 'income_tax',
  'ΕΦΚΑ / Ασφαλιστικά': 'insurance',
  Άλλο: 'other',
  // Αγγλικά (συχνό στιγμιότυπα / χειροκίνητα δεδομένα)
  VAT: 'vat',
  Payroll: 'payroll',
  ENFIA: 'enfia',
  'Income tax': 'income_tax',
  'EFKA / contributions': 'insurance',
  Other: 'other',
  'Property tax (ENFIA)': 'enfia',
};

const CATEGORY_SLUG_BY_NORMALIZED: Record<string, ObligationCategorySlug> = {
  vat: 'vat',
  payroll: 'payroll',
  enfia: 'enfia',
  'income tax': 'income_tax',
  income_tax: 'income_tax',
  'efka / contributions': 'insurance',
  efka: 'insurance',
  other: 'other',
};

/** Εντοπίζει γνωστή κατηγορία για tests / χρήση χωρίς i18n. */
export function resolveObligationCategorySlug(category: string): ObligationCategorySlug | null {
  const trimmed = category.trim();
  if (!trimmed) return null;
  const direct = CATEGORY_SLUG_BY_LABEL[trimmed];
  if (direct) return direct;
  const norm = trimmed.toLowerCase();
  return CATEGORY_SLUG_BY_NORMALIZED[norm] ?? null;
}

/** Μεταφρασμένη ετικέτα κατηγορίας· άγνωστες τιμές μένουν ως έχουν. */
export function obligationCategoryLabel(category: string, t: CommonT): string {
  const slug = resolveObligationCategorySlug(category);
  if (slug) {
    return String(t(`obligations.cats.${slug}`));
  }
  return category;
}

/** Μεταφρασμένη ετικέτα για τιμή Status από τη βάση (ίδιες με value του select). */
export function obligationStatusLabel(status: string, t: CommonT): string {
  switch (status) {
    case 'pending':
      return t('obligations.status.pending');
    case 'done':
      return t('obligations.status.done');
    case 'overdue':
      return t('obligations.status.overdue');
    case 'cancelled':
      return t('obligations.status.cancelled');
    default:
      return status;
  }
}
