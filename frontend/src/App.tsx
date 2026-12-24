import { LogoutOutlined, MenuOutlined } from '@ant-design/icons'
import { App as AntApp, Button, ConfigProvider, Layout, Spin } from 'antd'
import antArabic from 'antd/es/locale/ar_EG'
import enLocale from 'antd/es/locale/en_US'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { BrowserRouter } from 'react-router'
import { SignedInArea } from './app/SignedInArea'
import { theme } from './app/theme'
import { ErrorResult } from './components/ErrorResult'
import { LanguageSwitch } from './components/LanguageSwitch'
import { ChangePasswordPage } from './features/login/ChangePasswordPage'
import { LanguagePage } from './features/login/LanguagePage'
import { LoginPage } from './features/login/LoginPage'
import { useSession } from './features/session/useSession'
import type { Language } from './i18n'
import { AppBackground } from './motion/AppBackground'
import { FloatingCards } from './motion/FloatingCards'
import { followPointer, releasePointer } from './motion/pointer'
import { wave } from './motion/ripple'
import { toApiError } from './services/apiClient'

const datePicker = antArabic.DatePicker
const arLocale: typeof antArabic = {
  ...antArabic,
  // The full names of the days, which Ant Design uses, do not fit in the calendar.
  DatePicker: datePicker && {
    ...datePicker,
    lang: { ...datePicker.lang, shortWeekDays: ['ح', 'ن', 'ث', 'ر', 'خ', 'ج', 'س'] },
  },
}

export default function App() {
  const { state, signIn, changePassword, chooseLanguage, signOut, retry } = useSession()
  const { t, i18n } = useTranslation()
  const [menuOpen, setMenuOpen] = useState(false)
  const session = state.kind === 'signedIn' ? state.session : undefined
  const mustChooseLanguage = session?.language === null
  const mustChangePassword = !mustChooseLanguage && session?.mustChangePassword === true
  const ready = session !== undefined && !mustChooseLanguage && !mustChangePassword
  const language: Language = i18n.language === 'ar' ? 'ar' : 'en'
  const direction = language === 'ar' ? 'rtl' : 'ltr'

  useEffect(() => {
    document.documentElement.lang = language
    document.documentElement.dir = direction
    document.title = t('app.name')
  }, [language, direction, t])

  return (
    <ConfigProvider theme={theme} wave={wave} direction={direction} locale={language === 'ar' ? arLocale : enLocale}>
      <AntApp>
        <Layout className="app">
          <AppBackground />
          <Layout.Header className="app-header">
            {ready && (
              <Button
                className="menu-button"
                size="large"
                icon={<MenuOutlined />}
                aria-label={t('menu.title')}
                onClick={() => setMenuOpen(true)}
              />
            )}
            <img className="app-logo" src="/favicon.svg" alt="" />
            <span className="app-name">{t('app.name')}</span>
            <div className="app-actions">
              {!mustChooseLanguage && <LanguageSwitch onSave={session && chooseLanguage} />}
              {session && <SignOutButton onSignOut={signOut} />}
            </div>
          </Layout.Header>
          {ready ? (
            <BrowserRouter>
              <SignedInArea session={session} menuOpen={menuOpen} onMenuClose={() => setMenuOpen(false)} onLanguage={chooseLanguage} />
            </BrowserRouter>
          ) : (
            <Layout.Content className="app-content" onPointerMove={followPointer} onPointerLeave={releasePointer}>
              <FloatingCards />
              {state.kind === 'loading' && (
                <div role="status">
                  <Spin size="large" /> {t('app.loading')}
                </div>
              )}
              {state.kind === 'failed' && <ErrorResult error={state.error} onRetry={() => void retry()} />}
              {mustChooseLanguage && <LanguagePage onChoose={chooseLanguage} />}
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
