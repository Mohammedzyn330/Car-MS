import { ConfigProvider, Layout, Segmented } from 'antd'
import arLocale from 'antd/locale/ar_EG'
import enLocale from 'antd/locale/en_US'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { StatusPage } from './features/status/StatusPage'
import type { Language } from './i18n'

const theme = {
  token: {
    colorPrimary: '#0b5d4e',
    colorTextDescription: '#434343', // Help text must be easy to read.
    fontSize: 16,
    controlHeightLG: 52,
    fontFamily: "'Segoe UI', Tahoma, Arial, sans-serif",
  },
  components: {
    Layout: { headerBg: '#0b5d4e' },
    Segmented: { trackBg: '#063b31', itemColor: '#fff', itemHoverColor: '#fff', itemSelectedColor: '#063b31' },
  },
}

const languages: { value: Language; label: string }[] = [
  { value: 'en', label: 'English' },
  { value: 'ar', label: 'العربية' },
]

export default function App() {
  const { t, i18n } = useTranslation()
  const language: Language = i18n.language === 'ar' ? 'ar' : 'en'
  const direction = language === 'ar' ? 'rtl' : 'ltr'

  useEffect(() => {
    document.documentElement.lang = language
    document.documentElement.dir = direction
    document.title = t('app.name')
  }, [language, direction, t])

  return (
    <ConfigProvider theme={theme} direction={direction} locale={language === 'ar' ? arLocale : enLocale}>
      <Layout className="app">
        <Layout.Header className="app-header">
          <span className="app-name">{t('app.name')}</span>
          <Segmented<Language>
            aria-label={t('app.language')}
            options={languages}
            value={language}
            onChange={(next) => void i18n.changeLanguage(next)}
          />
        </Layout.Header>
        <Layout.Content className="app-content">
          <StatusPage />
        </Layout.Content>
      </Layout>
    </ConfigProvider>
  )
}
