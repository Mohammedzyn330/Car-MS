import { Button, Card, Result } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ErrorResult } from '../../components/ErrorResult'
import { toApiError, type ApiError } from '../../services/apiClient'
import { triggerDemoError } from '../../services/demoService'

/** Temporary page after signing in. The real home page comes with the app shell (task 1.10). */
export function HomePage({ email }: { email: string }) {
  const { t } = useTranslation()
  const [error, setError] = useState<ApiError>()

  if (error) return <ErrorResult error={error} onRetry={() => setError(undefined)} />

  return (
    <Card className="page-card">
      <Result
        status="success"
        title={t('home.title')}
        subTitle={<bdi>{email}</bdi>}
        extra={
          import.meta.env.DEV && (
            <Button
              type="link"
              onClick={() => void triggerDemoError().catch((caught: unknown) => setError(toApiError(caught)))}
            >
              {t('home.demoError')}
            </Button>
          )
        }
      />
    </Card>
  )
}
