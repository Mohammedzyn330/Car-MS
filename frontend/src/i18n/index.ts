import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import ar from './ar.json'
import en from './en.json'

export type Language = 'en' | 'ar'

export const languages: { value: Language; label: string }[] = [
  { value: 'en', label: 'English' },
  { value: 'ar', label: 'العربية' },
]

// `satisfies` makes the build fail if Arabic misses a text that English has.
const resources = {
  en: { translation: en },
  ar: { translation: ar satisfies typeof en },
}

declare module 'i18next' {
  interface CustomTypeOptions {
    resources: { translation: typeof en }
  }
}

const STORAGE_KEY = 'fems.language'

void i18n.use(initReactI18next).init({
  resources,
  // The login page starts in the language that was last used on this device.
  lng: localStorage.getItem(STORAGE_KEY) === 'ar' ? 'ar' : 'en',
  fallbackLng: 'en',
  initAsync: false,
  interpolation: { escapeValue: false }, // React already escapes.
})

i18n.on('languageChanged', (language) => localStorage.setItem(STORAGE_KEY, language))

export default i18n
