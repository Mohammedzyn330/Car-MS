import { LogoutOutlined } from '@ant-design/icons'
import { App as AntApp, Button, ConfigProvider, Layout, Segmented, Spin } from 'antd'
import arLocale from 'antd/locale/ar_EG'
import enLocale from 'antd/locale/en_US'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { ErrorResult } from './components/ErrorResult'
import { HomePage } from './features/home/HomePage'
import { LoginPage } from './features/login/LoginPage'
import { useSession } from './features/session/useSession'
import type { Language } from './i18n'
import { toApiError } from './services/apiClient'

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
  const { state, signIn, signOut, retry } = useSession()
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
      <AntApp>
        <Layout className="app">
          <Layout.Header className="app-header">
            <span className="app-name">{t('app.name')}</span>
            <div className="app-actions">
              <Segmented<Language>
                aria-label={t('app.language')}
                options={languages}
                value={language}
                onChange={(next) => void i18n.changeLanguage(next)}
              />
              {state.kind === 'signedIn' && <SignOutButton onSignOut={signOut} />}
            </div>
          </Layout.Header>
          <Layout.Content className="app-content">
            {state.kind === 'loading' && (
              <div role="status">
                <Spin size="large" /> {t('app.loading')}
              </div>
            )}
            {state.kind === 'failed' && <ErrorResult error={state.error} onRetry={() => void retry()} />}
            {state.kind === 'signedOut' && <LoginPage expired={state.expired} onSignIn={signIn} />}
            {state.kind === 'signedIn' && <HomePage email={state.session.email} />}
          </Layout.Content>
        </Layout>
      </AntApp>
    </ConfigProvider>
  )
}

function SignOutButton({ onSignOut }: { onSignOut: () => Promise<void> }) {
  const { t } = useTranslation()
  const { message } = AntApp.useApp()

  return (
    <Button
      icon={<LogoutOutlined />}
      onClick={() =>
        void onSignOut().catch((error: unknown) => message.error(t(`error.${toApiError(error).code}.text`)))
      }
    >
      <span className="sign-out-text">{t('app.signOut')}</span>
    </Button>
  )
}
