import { SaveOutlined } from '@ant-design/icons'
import { Alert, App, Button, Drawer, Form } from 'antd'
import type { NamePath } from 'antd/es/form/interface'
import { useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { toApiError, type ApiError } from '../services/apiClient'

interface FormDrawerProps<Input extends object> {
  title: string
  initial: Partial<Input>
  onSave: (input: Input) => Promise<unknown>
  /** After a successful save, or when the user cancels. */
  onClose: (saved: boolean) => void
  children: ReactNode
}

/** A form that slides in over the list. The caller mounts it when the form opens. */
export function FormDrawer<Input extends object>({ title, initial, onSave, onClose, children }: FormDrawerProps<Input>) {
  const { t } = useTranslation()
  const { message } = App.useApp()
  const [form] = Form.useForm<Input>()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError>()

  const save = async (input: Input) => {
    setBusy(true)
    setError(undefined)
    try {
      await onSave(input)
      message.success(t('form.saved'))
      onClose(true)
    } catch (caught) {
      const refused = toApiError(caught)
      const { field } = refused.details
      const name = Object.keys(form.getFieldsValue()).find((key) => key === field)
      if (name === undefined) setError(refused)
      else {
        const path = name as NamePath<Input>
        form.setFields([{ name: path, errors: [t(`error.${refused.code}.text`)] }])
        form.scrollToField(path, { block: 'center' })
      }
      setBusy(false)
    }
  }

  return (
    <Drawer
      open
      title={title}
      size={520}
      mask={{ closable: false }}
      onClose={() => onClose(false)}
      footer={
        <div className="form-footer">
          <Button size="large" onClick={() => onClose(false)}>
            {t('form.cancel')}
          </Button>
          <Button size="large" type="primary" icon={<SaveOutlined />} loading={busy} onClick={() => form.submit()}>
            {t('form.save')}
          </Button>
        </div>
      }
    >
      {error && (
        <Alert
          className="form-message"
          type="error"
          showIcon
          title={t(`error.${error.code}.title`)}
          description={t(`error.${error.code}.text`, { minutes: error.details.minutes })}
        />
      )}
      <Form<Input>
        form={form}
        layout="vertical"
        size="large"
        initialValues={initial}
        disabled={busy}
        scrollToFirstError={{ block: 'center' }}
        // The answer of the server is about the old value, and only fields with rules forget it by themselves.
        onValuesChange={(changed: Partial<Input>) =>
          form.setFields(Object.keys(changed).map((name) => ({ name: name as NamePath<Input>, errors: [] })))
        }
        onFinish={(input) => void save(input)}
      >
        {children}
      </Form>
    </Drawer>
  )
}
