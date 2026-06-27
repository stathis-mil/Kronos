'use client';

import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';

import { deepMerge } from '@/app/lib/deep-merge';
import elCore from '@/app/locales/el/core.json';
import elPanels from '@/app/locales/el/panels.json';
import enCore from '@/app/locales/en/core.json';
import enPanels from '@/app/locales/en/panels.json';

export const locales = ['el', 'en'] as const;
export type AppLocale = (typeof locales)[number];

/**
 * SSR / πρώτη ζωγραφιά πρέπει να ταιριάζουν· το `localStorage` δεν υπάρχει στον server.
 * Η προτίμηση χρήστη φορτώνεται μετά το hydration (δες `providers.tsx`).
 */
export const defaultUiLocale: AppLocale = 'el';

function readStoredLocale(): AppLocale {
  if (typeof window === 'undefined') return defaultUiLocale;
  try {
    return window.localStorage.getItem('kronos_locale') === 'en' ? 'en' : defaultUiLocale;
  } catch {
    return defaultUiLocale;
  }
}

/** Μετά το mount του client εφαρμόζει `kronos_locale` ώστε να μην σπάει το hydrate. */
export function syncPersistedUiLocale(): void {
  if (readStoredLocale() !== 'en') return;
  void i18n.changeLanguage('en');
}

/** Συνοπτικά αρχεία `core.json` + `panels.json` → ένα bundle namespace `common` (ίδια κλειδιά `t`). */
const elCommon = deepMerge(
  elCore as Record<string, unknown>,
  elPanels as Record<string, unknown>
) as typeof elCore & typeof elPanels;

const enCommon = deepMerge(
  enCore as Record<string, unknown>,
  enPanels as Record<string, unknown>
) as typeof enCore & typeof enPanels;

if (!i18n.isInitialized) {
  void i18n.use(initReactI18next).init({
    lng: defaultUiLocale,
    fallbackLng: 'el',
    supportedLngs: ['el', 'en'],
    defaultNS: 'common',
    ns: ['common'],
    resources: {
      el: { common: elCommon },
      en: { common: enCommon },
    },
    interpolation: { escapeValue: false },
    react: { useSuspense: false },
  });
}

export function setUiLocale(lang: AppLocale): void {
  if (typeof window !== 'undefined') {
    window.localStorage.setItem('kronos_locale', lang);
  }
  void i18n.changeLanguage(lang);
}

export { i18n };
