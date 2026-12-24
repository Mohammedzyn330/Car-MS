import { LockOutlined, LoginOutlined, MailOutlined } from '@ant-design/icons'
import { Alert, Button, Card, Form, Input, Typography } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { KineticText } from '../../motion/KineticText'
import { toApiError, type ApiError } from '../../services/apiClient'

interface LoginForm {
  email: string
  password: string
}

interface LoginPageProps {
  expired: boolean
  onSignIn: (email: string, password: string) => Promise<void>
}

export function LoginPage({ expired, onSignIn }: LoginPageProps) {
  const { t } = useTranslation()
  const [form] = Form.useForm<LoginForm>()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError>()

  const submit = async ({ email, password }: LoginForm) => {
    setBusy(true)
    setError(undefined)
    try {
      await onSignIn(email.trim(), password)
    } catch (caught) {
      setError(toApiError(caught))
      form.resetFields(['password'])
      setBusy(false)
    }
  }

  return (
    <Card className="login-card">
      <Typography.Title level={1} className="login-title">
        <KineticText text={t('login.title')} />
      </Typography.Title>

      {expired && !error && <Alert className="login-message" type="info" showIcon title={t('login.expired')} />}
      {error && (
        <Alert
          className="login-message"
          type="error"
          showIcon
          title={t(`error.${error.code}.title`)}
          description={t(`error.${error.code}.text`, { minutes: error.details.minutes })}
        />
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
        <Form.Item
          name="email"
          label={t('login.email')}
          rules={[
            { required: true, whitespace: true, message: t('login.emailMissing') },
            { type: 'email', transform: (value: string) => value.trim(), message: t('login.emailWrong') },
          ]}
        >
          <Input prefix={<MailOutlined />} dir="ltr" inputMode="email" autoComplete="username" autoCapitalize="none" maxLength={256} />
        </Form.Item>
        <Form.Item
          name="password"
          label={t('login.password')}
          rules={[{ required: true, message: t('login.passwordMissing') }]}
        >
          <Input.Password prefix={<LockOutlined />} dir="ltr" autoComplete="current-password" maxLength={256} />
        </Form.Item>
        <Button type="primary" htmlType="submit" block loading={busy} icon={<LoginOutlined />}>
          {t('login.submit')}
        </Button>
      </Form>

      <Typography.Paragraph className="login-help">{t('login.forgot')}</Typography.Paragraph>
    </Card>
  )
}
