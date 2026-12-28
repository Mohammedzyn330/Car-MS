import { App, Button } from 'antd'
import { useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { toApiError } from '../services/apiClient'

interface FileButtonProps {
  label: string
  icon: ReactNode
  /** The kinds of file the device offers. A phone then also offers its camera. */
  accept: string
  /** Opens the camera of a phone instead of its files. */
  camera?: boolean
  type?: 'primary'
  /** Turn off when the file is only checked, not saved. */
  saysSaved?: boolean
  onFile: (file: File) => Promise<void>
}

/** One big button that chooses a file and sends it at once. */
export function FileButton({ label, icon, accept, camera, type, saysSaved = true, onFile }: FileButtonProps) {
  const { t } = useTranslation()
  const { message } = App.useApp()
  const input = useRef<HTMLInputElement>(null)
  const [busy, setBusy] = useState(false)

  const send = async (file: File) => {
    setBusy(true)
    try {
      await onFile(file)
      if (saysSaved) void message.success(t('files.saved'))
    } catch (caught) {
      const { code } = toApiError(caught)
      void message.error(`${t(`error.${code}.title`)}. ${t(`error.${code}.text`)}`, 8)
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <Button type={type} icon={icon} loading={busy} onClick={() => input.current?.click()}>
        {label}
      </Button>
      <input
        // Not `hidden`: the form styles of Ant Design show file inputs again.
        ref={input} type="file" accept={accept} capture={camera ? 'environment' : undefined} style={{ display: 'none' }} aria-label={label}
        onChange={(event) => {
          const file = event.target.files?.[0]
          event.target.value = '' // The same file can be chosen again after a mistake.
          if (file) void send(file)
        }}
      />
    </>
  )
}
