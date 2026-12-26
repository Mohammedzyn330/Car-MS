import { CheckSquareOutlined, EyeOutlined } from '@ant-design/icons'
import { Button, Card, Pagination, Segmented, Spin, Typography } from 'antd'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { formatMoment } from '../../components/dates'
import { ErrorResult } from '../../components/ErrorResult'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import { listDecided, listWaiting, PAGE_SIZE, type ApprovalItem } from '../../services/approvals'
import { toReference } from '../../services/pickLists'
import { actionLooks, statusLooks } from '../expenses/looks'
import { formatMoney } from '../expenses/money'
import { ApprovalDrawer } from './ApprovalDrawer'

type Tab = 'waiting' | 'decided'

/** What waits for this user, and what they decided before. */
export function ToApprovePage() {
  const { t } = useTranslation()
  const [tab, setTab] = useState<Tab>('waiting')
  const [page, setPage] = useState(1)
  const [open, setOpen] = useState<number>()
  const waiting = useLoad(listWaiting)
  const decided = useLoad(useCallback(() => listDecided(page), [page]))
  const shown = tab === 'waiting' ? waiting : decided
  const items = tab === 'waiting' ? waiting.data : decided.data?.items

  return (
    <Card className="list-card dated-list request-list">
      <div className="list-head">
        <Typography.Title level={1} className="list-title">{t('approvals.title')}</Typography.Title>
      </div>
      <Segmented
        className="request-filter" size="large" block value={tab} onChange={setTab}
        options={[
          {
            value: 'waiting' as const,
            label: waiting.data ? `${t('approvals.waiting')} (${waiting.data.length})` : t('approvals.waiting'),
          },
          { value: 'decided' as const, label: t('approvals.decided') },
        ]}
      />
      {shown.error && <ErrorResult error={shown.error} onRetry={shown.reload} />}
      {shown.loading && !items && <Spin />}
      {items?.length === 0 && <p>{t(tab === 'waiting' ? 'approvals.nothingWaits' : 'approvals.nothingDecided')}</p>}
      <ul>
        {items?.map((item) => (
          <li key={item.requestId}>
            <Item item={item} />
            <Button
              type={tab === 'waiting' ? 'primary' : undefined}
              icon={tab === 'waiting' ? <CheckSquareOutlined /> : <EyeOutlined />}
              onClick={() => setOpen(item.requestId)}
            >
              {t(tab === 'waiting' ? 'approvals.check' : 'expenses.view')}
            </Button>
          </li>
        ))}
      </ul>
      {tab === 'decided' && decided.data !== undefined && decided.data.total > PAGE_SIZE && (
        <Pagination
          align="center" current={page} pageSize={PAGE_SIZE} total={decided.data.total} showSizeChanger={false}
          onChange={setPage}
        />
      )}
      {open !== undefined && (
        <ApprovalDrawer
          id={open}
          onClose={() => {
            setOpen(undefined)
            waiting.reload()
            decided.reload()
          }}
        />
      )}
    </Card>
  )
}

function Item({ item }: { item: ApprovalItem }) {
  const { t, i18n } = useTranslation()
  return (
    <div className="dated-text">
      <strong><bdi>{item.requester}</bdi></strong>{' '}
      {item.myAction && <StatusTag look={statusLooks[item.status]} label={t(`requestStatus.${item.status}`)} />}
      {item.isInvoiceException && <StatusTag look="waiting" label={t('approvals.noReceipt')} />}
      {item.duplicateSuspected && <StatusTag look="waiting" label={t('approvals.sameReceipt')} />}
      {item.fineLiability && <StatusTag look="waiting" label={t('approvals.fine')} />}
      {item.waitsForAnswer && <StatusTag look="info" label={t('approvals.waitsForAnswer')} />}
      <div>
        <bdi>{toReference(item.category, i18n.language).name}</bdi>
        {item.requestType === 'Advance' && <> · {t('requestType.Advance')}</>}
      </div>
      <div className="request-amount"><bdi>{formatMoney(item.totalAmount)}</bdi></div>
      <div className="secondary">
        <div><bdi>{item.requestNo}</bdi> · <bdi>{item.vehicle}</bdi></div>
        <div>{t('approvals.sentOn')} <bdi>{formatMoment(item.sentAt)}</bdi></div>
      </div>
      {item.myAction && item.myActionAt && (
        <div className="my-decision">
          {t('approvals.you')} <StatusTag look={actionLooks[item.myAction]} label={t(`approvalAction.${item.myAction}`)} />
          <span className="secondary"><bdi>{formatMoment(item.myActionAt)}</bdi></span>
        </div>
      )}
    </div>
  )
}
