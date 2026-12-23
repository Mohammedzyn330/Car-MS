import { ReloadOutlined } from '@ant-design/icons'
import { Button, Card, Result, Spin } from 'antd'
import { useCallback, useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../../services/apiClient'
import { checkHealth, triggerDemoError } from '../../services/healthService'

type State = { kind: 'loading' } | { kind: 'ok' } | { kind: 'error'; error: ApiError }

/** Temporary start page: shows that the frontend and the API work together. Replaced by the app shell (task 1.10). */
export function StatusPage() {
  const { t } = useTranslation()
  const [state, setState] = useState<State>({ kind: 'loading' })
  const latestRun = useRef(0)

  const run = useCallback(async (call: () => Promise<void>) => {
    const thisRun = ++latestRun.current
    let next: State
    try {
      await call()
      next = { kind: 'ok' }
    } catch (error) {
      next = { kind: 'error', error: error instanceof ApiError ? error : new ApiError('unexpected_error') }
    }
    // Ignore an old answer that arrives after a newer check.
    if (thisRun === latestRun.current) setState(next)
  }, [])

  useEffect(() => {
    void run(checkHealth)
  }, [run])

  const runFromButton = (call: () => Promise<void>) => {
    setState({ kind: 'loading' })
    void run(call)
  }

  if (state.kind === 'loading') {
    return (
      <div role="status">
        <Spin size="large" /> {t('status.loading')}
      </div>
    )
  }

  const actions = [
    <Button key="check" type="primary" size="large" icon={<ReloadOutlined />} onClick={() => runFromButton(checkHealth)}>
      {t('status.checkAgain')}
    </Button>,
    import.meta.env.DEV && (
      <Button key="demo" type="link" onClick={() => runFromButton(triggerDemoError)}>
        {t('status.demoError')}
      </Button>
    ),
  ]

  if (state.kind === 'ok') {
    return (
      <Card className="status-card">
        <Result status="success" title={t('status.okTitle')} subTitle={t('status.okText')} extra={actions} />
      </Card>
    )
  }

  const { code, reference } = state.error
  return (
    <Card className="status-card" role="alert">
      <Result
        status="error"
        title={t(`error.${code}.title`)}
        subTitle={
          <>
            <div>{t(`error.${code}.text`)}</div>
            {reference && (
              <div>
                {t('status.reference')}{' '}
                <bdi dir="ltr" className="reference">
                  {reference}
                </bdi>
              </div>
            )}
          </>
        }
        extra={actions}
      />
    </Card>
  )
}
