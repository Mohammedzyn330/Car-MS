import { Alert, Button, Card, Typography } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { languages, type Language } from '../../i18n'
import { toApiError, type ApiError } from '../../services/apiClient'

/** The first login. In both languages, because we do not know yet which one the user reads. */
export function LanguagePage({ onChoose }: { onChoose: (language: Language) => Promise<void> }) {
  const { t, i18n } = useTranslation()
  const [busy, setBusy] = useState<Language>()
  const [error, setError] = useState<ApiError>()

  const choose = async (language: Language) => {
    setBusy(language)
    setError(undefined)
    try {
      await i18n.changeLanguage(language)
      await onChoose(language)
    } catch (caught) {
      setError(toApiError(caught))
      setBusy(undefined)
    }
  }

  return (
    <Card className="login-card">
      <Typography.Title level={1} className="login-title">
        <span lang="en">Choose your language</span>
        <br />
        <span lang="ar">اختر لغتك</span>
      </Typography.Title>
      {error && (
        <Alert className="login-message" type="error" showIcon title={t(`error.${error.code}.title`)}
          description={t(`error.${error.code}.text`)} />
      )}
      <div className="language-choice">
        {languages.map(({ value, label }) => (
          <Button
            key={value} size="large" lang={value} loading={busy === value} disabled={busy !== undefined}
            onClick={() => void choose(value)}
          >
            {label}
          </Button>
        ))}
      </div>
    </Card>
  )
}
