import { EditOutlined, EyeOutlined, PlusOutlined, WalletOutlined } from '@ant-design/icons'
import { Button, Card, Segmented, Spin, Typography } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { formatDate } from '../../components/dates'
import { ErrorResult } from '../../components/ErrorResult'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import { listRequests, openQuestion, type ExpenseRequest, type RequestType } from '../../services/expenses'
import { toReference } from '../../services/pickLists'
import { useCan } from '../session/SessionContext'
import { ExpenseDrawer } from './ExpenseDrawer'
import { formatMoney } from './money'

/** "Sent" is every request that is not a draft, whatever was decided. */
type Filter = 'all' | 'draft' | 'sent'

const statusLooks = {
  Draft: 'info', Submitted: 'waiting', PendingApproval: 'waiting', CorrectionRequired: 'info', Resubmitted: 'waiting',
  Approved: 'good', Rejected: 'bad',
} as const

/** The employee may still change it. */
const isOpen = ({ status }: ExpenseRequest) => status === 'Draft' || status === 'CorrectionRequired'

function buttonText(request: ExpenseRequest) {
  if (request.status === 'Draft') return 'continue'
  if (request.status === 'CorrectionRequired') return 'correct'
  return openQuestion(request) ? 'giveAnswer' : 'view'
}

export function MyRequestsPage() {
  const { t, i18n } = useTranslation()
  const canCreate = useCan('expense.create')
  const { data, error, loading, reload } = useLoad(listRequests)
  const [filter, setFilter] = useState<Filter>('all')
  const matching = (wanted: Filter) =>
    data?.filter(({ status }) => wanted === 'all' || (status === 'Draft') === (wanted === 'draft')) ?? []
  const shown = matching(filter)
  const [open, setOpen] = useState<{ type: RequestType; request?: ExpenseRequest }>()

  return (
    <Card className="list-card dated-list request-list">
      <div className="list-head">
        <Typography.Title level={1} className="list-title">
          {t('expenses.title')}
        </Typography.Title>
        {canCreate && !error && (
          <div className="list-actions">
            <Button type="primary" size="large" icon={<PlusOutlined />} onClick={() => setOpen({ type: 'Reimbursement' })}>
              {t('expenses.add')}
            </Button>
            <Button size="large" icon={<WalletOutlined />} onClick={() => setOpen({ type: 'Advance' })}>
              {t('expenses.addAdvance')}
            </Button>
          </div>
        )}
      </div>
      {error && <ErrorResult error={error} onRetry={reload} />}
      {loading && !data && <Spin />}
      {data?.length === 0 && <p>{t('expenses.empty')}</p>}
      {data !== undefined && data.length > 0 && (
        <Segmented
          className="request-filter" size="large" block value={filter} onChange={setFilter}
          options={[
            { value: 'all' as const, label: `${t('expenses.all')} (${data.length})` },
            { value: 'draft' as const, label: `${t('requestStatus.Draft')} (${matching('draft').length})` },
            { value: 'sent' as const, label: `${t('requestStatus.Submitted')} (${matching('sent').length})` },
          ]}
        />
      )}
      {data !== undefined && data.length > 0 && shown.length === 0 && <p>{t('expenses.noneHere')}</p>}
      <ul>
        {shown.map((request) => (
          <li key={request.id}>
            <div className="dated-text">
              <strong>
                <bdi>
                  {request.category ? toReference(request.category, i18n.language).name : t('expenses.noCategory')}
                </bdi>
              </strong>{' '}
              <StatusTag look={statusLooks[request.status]} label={t(`requestStatus.${request.status}`)} />
              {openQuestion(request) && <StatusTag look="info" label={t('expenses.question')} />}
              {request.duplicateSuspected && <StatusTag look="waiting" label={t('expenses.toCheck')} />}
              <div>{t(`requestType.${request.requestType}`)}</div>
              {request.requestNo && (
                <div className="secondary">
                  <bdi>{request.requestNo}</bdi>
                </div>
              )}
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
              icon={isOpen(request) || openQuestion(request) ? <EditOutlined /> : <EyeOutlined />}
              type={request.status === 'CorrectionRequired' || openQuestion(request) ? 'primary' : undefined}
              onClick={() => setOpen({ type: request.requestType, request })}
            >
              {t(`expenses.${buttonText(request)}`)}
            </Button>
          </li>
        ))}
      </ul>
      {open && (
        <ExpenseDrawer
          type={open.type}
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
