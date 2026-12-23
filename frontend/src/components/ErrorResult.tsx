import { ReloadOutlined } from '@ant-design/icons'
import { Button, Card, Result } from 'antd'
import { useTranslation } from 'react-i18next'
import type { ApiError } from '../services/apiClient'

/** Full-page error: what happened, what to do, and a reference for support. */
export function ErrorResult({ error, onRetry }: { error: ApiError; onRetry: () => void }) {
  const { t } = useTranslation()
  const { reference, minutes } = error.details

  return (
    <Card className="page-card" role="alert">
      <Result
        status="error"
        title={t(`error.${error.code}.title`)}
        subTitle={
          <>
            <div>{t(`error.${error.code}.text`, { minutes })}</div>
            {reference && (
              <div>
                {t('error.reference')}{' '}
                <bdi dir="ltr" className="reference">
                  {reference}
                </bdi>
              </div>
            )}
          </>
        }
        extra={
          <Button type="primary" size="large" icon={<ReloadOutlined />} onClick={onRetry}>
            {t('error.tryAgain')}
          </Button>
        }
      />
    </Card>
  )
}
