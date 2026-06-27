'use client';

import type { ReactNode } from 'react';
import { useEffect } from 'react';
import { I18nextProvider } from 'react-i18next';

import { i18n, syncPersistedUiLocale } from '@/app/lib/i18n';

export function Providers({ children }: { children: ReactNode }) {
  useEffect(() => {
    syncPersistedUiLocale();
  }, []);

  return <I18nextProvider i18n={i18n}>{children}</I18nextProvider>;
}
