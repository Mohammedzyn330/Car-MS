import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import ar from './ar.json'
import en from './en.json'

export type Language = 'en' | 'ar'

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

void i18n.use(initReactI18next).init({
  resources,
  lng: 'en',
  fallbackLng: 'en',
  initAsync: false,
  interpolation: { escapeValue: false }, // React already escapes.
})

export default i18n
