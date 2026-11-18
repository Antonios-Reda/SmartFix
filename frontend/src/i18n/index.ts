import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import ar from './locales/ar/common.json';
import en from './locales/en/common.json';

export const SUPPORTED_LANGUAGES = ['ar', 'en'] as const;
export type SupportedLanguage = (typeof SUPPORTED_LANGUAGES)[number];
const STORAGE_KEY = 'smartfix.language';

export function isRtl(language: string): boolean {
  return language.toLowerCase().startsWith('ar');
}

function detectLanguage(): SupportedLanguage {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY);
    if (stored === 'ar' || stored === 'en') return stored;
  } catch {
    /* ignore */
  }
  const nav = (typeof navigator !== 'undefined' ? navigator.language : 'ar') ?? 'ar';
  return nav.toLowerCase().startsWith('en') ? 'en' : 'ar';
}

void i18n.use(initReactI18next).init({
  resources: { ar: { common: ar }, en: { common: en } },
  lng: detectLanguage(),
  fallbackLng: 'en',
  defaultNS: 'common',
  ns: ['common'],
  interpolation: { escapeValue: false }, // React escapes by default; values are never rendered as HTML.
  returnNull: false,
});

i18n.on('languageChanged', (lng) => {
  try {
    window.localStorage.setItem(STORAGE_KEY, lng);
  } catch {
    /* ignore */
  }
});

export default i18n;
