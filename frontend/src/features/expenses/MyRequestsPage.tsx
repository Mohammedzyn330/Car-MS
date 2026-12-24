import { EditOutlined, EyeOutlined, PlusOutlined } from '@ant-design/icons'
import { Button, Card, Spin, Typography } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { formatDate } from '../../components/dates'
import { ErrorResult } from '../../components/ErrorResult'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import { listRequests, type ExpenseRequest } from '../../services/expenses'
import { toReference } from '../../services/pickLists'
import { useCan } from '../session/SessionContext'
import { ExpenseDrawer } from './ExpenseDrawer'
import { formatMoney } from './money'

export function MyRequestsPage() {
  const { t, i18n } = useTranslation()
  const canCreate = useCan('expense.create')
  const { data, error, loading, reload } = useLoad(listRequests)
  const [open, setOpen] = useState<{ request?: ExpenseRequest }>()

  return (
    <Card className="list-card dated-list request-list">
      <div className="list-head">
        <Typography.Title level={1} className="list-title">
          {t('expenses.title')}
        </Typography.Title>
        {canCreate && !error && (
          <Button type="primary" size="large" icon={<PlusOutlined />} onClick={() => setOpen({})}>
            {t('expenses.add')}
          </Button>
        )}
      </div>
      {error && <ErrorResult error={error} onRetry={reload} />}
      {loading && !data && <Spin />}
      {data?.length === 0 && <p>{t('expenses.empty')}</p>}
      <ul>
        {data?.map((request) => (
          <li key={request.id}>
            <div className="dated-text">
              <strong>
                <bdi>
                  {request.category ? toReference(request.category, i18n.language).name : t('expenses.noCategory')}
                </bdi>
              </strong>{' '}
              <StatusTag
                look={request.status === 'Draft' ? 'info' : 'waiting'} label={t(`requestStatus.${request.status}`)}
              />
              <div className="request-amount">
                <bdi>{request.totalAmount === null ? t('expenses.noAmount') : formatMoney(request.totalAmount)}</bdi>
              </div>
              <div className="secondary">
                {request.expenseDate && <bdi>{formatDate(request.expenseDate)}</bdi>}
                {request.vehicle && (
                  <div>
                    <bdi>{request.vehicle.name}</bdi>
                  </div>
                )}
              </div>
            </div>
            <Button
              icon={request.status === 'Draft' ? <EditOutlined /> : <EyeOutlined />}
              onClick={() => setOpen({ request })}
            >
              {t(request.status === 'Draft' ? 'expenses.continue' : 'expenses.view')}
            </Button>
          </li>
        ))}
      </ul>
      {open && (
        <ExpenseDrawer
          request={open.request}
          onClose={() => {
            setOpen(undefined)
            reload()
          }}
        />
      )}
    </Card>
  )
}
