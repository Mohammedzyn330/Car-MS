import { App, Segmented } from 'antd'
import { useTranslation } from 'react-i18next'
import { languages, type Language } from '../i18n'
import { toApiError } from '../services/apiClient'

interface LanguageSwitchProps {
  size?: 'large'
  /** Saves the choice for the user. Before the login only this device remembers it. */
  onSave?: (language: Language) => Promise<void>
}

export function LanguageSwitch({ size, onSave }: LanguageSwitchProps) {
  const { t, i18n } = useTranslation()
  const { message } = App.useApp()

  const change = async (next: Language) => {
    await i18n.changeLanguage(next)
    try {
      await onSave?.(next)
    } catch (error) {
      message.error(i18n.t(`error.${toApiError(error).code}.text`))
    }
  }

  return (
    <Segmented<Language>
      size={size}
      aria-label={t('app.language')}
      options={languages}
      value={i18n.language === 'ar' ? 'ar' : 'en'}
      onChange={(next) => void change(next)}
    />
  )
}
