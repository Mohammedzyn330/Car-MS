import { LogoutOutlined, MenuOutlined } from '@ant-design/icons'
import { App as AntApp, Button, ConfigProvider, Layout, Segmented, Spin } from 'antd'
import antArabic from 'antd/es/locale/ar_EG'
import enLocale from 'antd/es/locale/en_US'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { BrowserRouter } from 'react-router'
import { SignedInArea } from './app/SignedInArea'
import { ErrorResult } from './components/ErrorResult'
import { ChangePasswordPage } from './features/login/ChangePasswordPage'
import { LoginPage } from './features/login/LoginPage'
import { useSession } from './features/session/useSession'
import type { Language } from './i18n'
import { toApiError } from './services/apiClient'

const theme = {
  token: {
    colorPrimary: '#0b5d4e',
    colorTextDescription: '#434343', // Help text must be easy to read.
    colorTextPlaceholder: '#6b6b6b',
    fontSize: 16,
    controlHeightLG: 52,
    fontFamily: "'Segoe UI', Tahoma, Arial, sans-serif",
  },
  components: {
    Menu: { itemSelectedBg: '#dceeea', itemSelectedColor: '#063b31', itemHeight: 48 },
    Layout: { headerBg: '#0b5d4e' },
    Segmented: { trackBg: '#063b31', itemColor: '#fff', itemHoverColor: '#fff', itemSelectedColor: '#063b31' },
  },
}

const datePicker = antArabic.DatePicker
const arLocale: typeof antArabic = {
  ...antArabic,
  // The full names of the days, which Ant Design uses, do not fit in the calendar.
  DatePicker: datePicker && {
    ...datePicker,
    lang: { ...datePicker.lang, shortWeekDays: ['ح', 'ن', 'ث', 'ر', 'خ', 'ج', 'س'] },
  },
}

const languages: { value: Language; label: string }[] = [
  { value: 'en', label: 'English' },
  { value: 'ar', label: 'العربية' },
]

export default function App() {
  const { state, signIn, changePassword, signOut, retry } = useSession()
  const { t, i18n } = useTranslation()
  const [menuOpen, setMenuOpen] = useState(false)
  const mustChangePassword = state.kind === 'signedIn' && state.session.mustChangePassword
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
            {state.kind === 'signedIn' && !mustChangePassword && (
              <Button
                className="menu-button"
                size="large"
                icon={<MenuOutlined />}
                aria-label={t('menu.title')}
                onClick={() => setMenuOpen(true)}
              />
            )}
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
          {state.kind === 'signedIn' && !mustChangePassword ? (
            <BrowserRouter>
              <SignedInArea session={state.session} menuOpen={menuOpen} onMenuClose={() => setMenuOpen(false)} />
            </BrowserRouter>
          ) : (
            <Layout.Content className="app-content">
              {state.kind === 'loading' && (
                <div role="status">
                  <Spin size="large" /> {t('app.loading')}
                </div>
              )}
              {state.kind === 'failed' && <ErrorResult error={state.error} onRetry={() => void retry()} />}
              {mustChangePassword && <ChangePasswordPage onChange={changePassword} />}
              {state.kind === 'signedOut' && <LoginPage expired={state.expired} onSignIn={signIn} />}
            </Layout.Content>
          )}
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
