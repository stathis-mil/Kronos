import { describe, expect, it } from 'vitest';

import { resolveObligationCategorySlug } from './obligations-display';

describe('resolveObligationCategorySlug', () => {
  it('αγνωρίζει τις ελληνικές τιμές αποθήκευσης της εφαρμογής', () => {
    expect(resolveObligationCategorySlug('ΦΠΑ')).toBe('vat');
    expect(resolveObligationCategorySlug('Άλλο')).toBe('other');
    expect(resolveObligationCategorySlug('  ΕΝΦΙΑ  ')).toBe('enfia');
  });

  it('αγνωρίζει κοινές αγγλικές ετικέτες από εισαγωγές', () => {
    expect(resolveObligationCategorySlug('VAT')).toBe('vat');
    expect(resolveObligationCategorySlug('Income tax')).toBe('income_tax');
    expect(resolveObligationCategorySlug('income_tax')).toBe('income_tax');
  });

  it('επιστρέφει null για άγνωστη κατηγορία', () => {
    expect(resolveObligationCategorySlug('Χειροποίητη ετικέτα')).toBe(null);
    expect(resolveObligationCategorySlug('')).toBe(null);
  });
});
