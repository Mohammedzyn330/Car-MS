import { CheckOutlined, LockOutlined } from '@ant-design/icons'
import { Alert, Button, Card, Form, Input, Typography } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { KineticText } from '../../motion/KineticText'
import { toApiError, type ApiError } from '../../services/apiClient'

interface PasswordForm {
  currentPassword: string
  newPassword: string
  repeated: string
}

/** The first login: the user replaces the temporary password from the admin. */
export function ChangePasswordPage({ onChange }: { onChange: (current: string, next: string) => Promise<void> }) {
  const { t } = useTranslation()
  const [form] = Form.useForm<PasswordForm>()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError>()

  const submit = async ({ currentPassword, newPassword }: PasswordForm) => {
    setBusy(true)
    setError(undefined)
    try {
      await onChange(currentPassword, newPassword)
    } catch (caught) {
      const refused = toApiError(caught)
      const { field } = refused.details
      if (field === 'currentPassword' || field === 'newPassword') {
        form.setFields([{ name: field, errors: [t(`error.${refused.code}.text`)] }])
      } else {
        setError(refused)
      }
      setBusy(false)
    }
  }

  const required = { required: true, message: t('form.required') }
  return (
    <Card className="login-card">
      <Typography.Title level={1} className="login-title">
        <KineticText text={t('password.title')} />
      </Typography.Title>
      {error ? (
        <Alert
          className="login-message"
          type="error"
          showIcon
          title={t(`error.${error.code}.title`)}
          description={t(`error.${error.code}.text`, { minutes: error.details.minutes })}
        />
      ) : (
        <Alert className="login-message" type="info" showIcon title={t('password.why')} />
      )}
      <Form
        form={form}
        layout="vertical"
        size="large"
        requiredMark={false}
        validateTrigger="onSubmit"
        disabled={busy}
        onFinish={(values) => void submit(values)}
      >
        <Form.Item name="currentPassword" label={t('password.current')} rules={[required]}>
          <Input.Password prefix={<LockOutlined />} dir="ltr" autoComplete="current-password" maxLength={256} />
        </Form.Item>
        <Form.Item name="newPassword" label={t('password.new')} extra={t('password.rules')} rules={[required]}>
          <Input.Password prefix={<LockOutlined />} dir="ltr" autoComplete="new-password" maxLength={256} />
        </Form.Item>
        <Form.Item
          name="repeated"
          label={t('password.repeat')}
          rules={[
            required,
            ({ getFieldValue }) => ({
              validator: (_, value) =>
                !value || value === getFieldValue('newPassword')
                  ? Promise.resolve()
                  : Promise.reject(new Error(t('password.different'))),
            }),
          ]}
        >
          <Input.Password prefix={<LockOutlined />} dir="ltr" autoComplete="new-password" maxLength={256} />
        </Form.Item>
        <Button type="primary" htmlType="submit" block loading={busy} icon={<CheckOutlined />}>
          {t('password.submit')}
        </Button>
      </Form>
    </Card>
  )
}
