import { CheckOutlined, CloseOutlined, EditOutlined, PaperClipOutlined, QuestionCircleOutlined } from '@ant-design/icons'
import { Alert, App, Button, Drawer, Input, Modal, Radio, Spin, Typography } from 'antd'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { formatDate } from '../../components/dates'
import { ErrorResult } from '../../components/ErrorResult'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import { toApiError, type ApiError } from '../../services/apiClient'
import { decide, loadApproval, receiptUrl, type Approval, type Decision } from '../../services/approvals'
import { openQuestion } from '../../services/expenses'
import { toReference } from '../../services/pickLists'
import { formatMoney } from '../expenses/money'
import { statusLooks } from '../expenses/looks'
import { Decisions, Details, EarlierList } from '../expenses/RequestParts'

/** The decisions that need a reason, each with its own words. */
type WithReason = 'Reject' | 'RequestCorrection' | 'RequestInformation'
/** True when it was saved. */
type Send = (decision: Omit<Decision, 'stepId'>) => Promise<boolean>

const stepLooks = { Waiting: 'off', Active: 'waiting', Skipped: 'off', Approved: 'good', Rejected: 'bad' } as const

/** One request, with everything to decide about it. */
export function ApprovalDrawer({ id, onClose }: { id: number; onClose: () => void }) {
  const { t } = useTranslation()
  const { message } = App.useApp()
  const loaded = useLoad(useCallback(() => loadApproval(id), [id]))
  const [changed, setChanged] = useState<Approval>()
  const [asking, setAsking] = useState<WithReason>()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError>()
  const approval = changed ?? loaded.data
  const fineOpen = approval !== undefined && activeStep(approval)?.isFineDecision === true
    && approval.fineLiability !== 'CompanyCost'

  const ask = (action: WithReason) => {
    setError(undefined)
    setAsking(action)
  }

  const send: Send = async (decision) => {
    if (!approval?.stepId) return false
    setBusy(true)
    setError(undefined)
    try {
      const now = await decide(id, { ...decision, stepId: approval.stepId })
      void message.success(t(`approvals.done.${decision.action}`))
      if (decision.action === 'DecideFine') setChanged(now)
      else onClose()
      return true
    } catch (caught) {
      const refused = toApiError(caught)
      setError(refused)
      // Someone else was faster: show what happened. After any other error, what was typed stays.
      if (refused.code === 'not_waiting_for_you') {
        setAsking(undefined)
        setChanged(undefined)
        loaded.reload()
      }
      return false
    } finally {
      setBusy(false)
    }
  }

  return (
    <Drawer
      open size={960} onClose={onClose} className="approval"
      title={approval?.requestNo ? <bdi>{approval.requestNo}</bdi> : t('expenses.request')}
      footer={approval?.stepId && (
        <>
          {fineOpen && <p className="secondary">{t('approvals.fineFirst')}</p>}
          <div className="form-footer approval-actions">
            <Button size="large" icon={<QuestionCircleOutlined />} disabled={busy} onClick={() => ask('RequestInformation')}>
              {t('approvals.ask')}
            </Button>
            <Button size="large" icon={<EditOutlined />} disabled={busy} onClick={() => ask('RequestCorrection')}>
              {t('approvals.sendBack')}
            </Button>
            <Button size="large" danger icon={<CloseOutlined />} disabled={busy} onClick={() => ask('Reject')}>
              {t('approvals.reject')}
            </Button>
            <Button
              size="large" type="primary" icon={<CheckOutlined />} loading={busy} disabled={fineOpen}
              onClick={() => void send({ action: 'Approve' })}
            >
              {t('approvals.approve')}
            </Button>
          </div>
        </>
      )}
    >
      {error && !asking && <ErrorAlert error={error} />}
      {loaded.error && <ErrorResult error={loaded.error} onRetry={loaded.reload} />}
      {!approval && loaded.loading && <Spin />}
      {approval && <Content approval={approval} busy={busy} send={send} />}
      {asking && (
        <ReasonDialog
          action={asking} busy={busy} error={error} send={send}
          onCancel={() => {
            setAsking(undefined)
            setError(undefined)
          }}
        />
      )}
    </Drawer>
  )
}

function ErrorAlert({ error: { code } }: { error: ApiError }) {
  const { t } = useTranslation()
  return (
    <Alert className="form-message" type="error" showIcon title={t(`error.${code}.title`)} description={t(`error.${code}.text`)} />
  )
}

const activeStep = ({ steps, stepId }: Approval) =>
  stepId === null ? undefined : steps.find(({ state }) => state === 'Active')

function Content({ approval, busy, send }: { approval: Approval; busy: boolean; send: Send }) {
  const { t, i18n } = useTranslation()
  const { content, attachments, earlierVersions, status } = approval
  return (
    <>
      <div className="approval-head">
        <div>
          <strong><bdi>{approval.requester}</bdi></strong>{' '}
          <StatusTag look={statusLooks[status]} label={t(`requestStatus.${status}`)} />
        </div>
        <div className="approval-amount"><bdi>{formatMoney(content.totalAmount)}</bdi></div>
        <div>
          <bdi>{toReference(content.category, i18n.language).name}</bdi>
          {content.requestType === 'Advance' && <> · {t('requestType.Advance')}</>}
        </div>
      </div>
      <Warnings approval={approval} />
      {activeStep(approval)?.isFineDecision && <FineForm approval={approval} busy={busy} send={send} />}
      <div className="approval-columns">
        <section aria-label={t('approvals.files')}>
          {attachments.length === 0 && <p className="secondary">{t('approvals.noFiles')}</p>}
          {attachments.map((file) => {
            const url = receiptUrl(approval.requestId, file.id)
            return file.isImage ? (
              <a key={file.id} href={url} download>
                <img className="receipt-image" src={url} alt={`${t(`attachmentKind.${file.kind}`)}: ${file.fileName}`} />
              </a>
            ) : (
              <Button key={file.id} className="receipt-file" size="large" icon={<PaperClipOutlined />} href={url} download>
                <span>{t(`attachmentKind.${file.kind}`)}: <bdi>{file.fileName}</bdi></span>
              </Button>
            )
          })}
        </section>
        <div>
          <Details request={{
            ...content, supplier: null, requestNo: approval.requestNo, isInvoiceException: approval.isInvoiceException,
            invoiceExceptionReason: approval.invoiceExceptionReason, fineLiability: approval.fineLiability,
          }} />
        </div>
      </div>
      <Steps approval={approval} />
      <Decisions request={approval} />
      {earlierVersions.length > 0 && <EarlierList title="approvals.earlier" versions={earlierVersions} />}
    </>
  )
}

/** What the approver has to know before approving. */
function Warnings({ approval }: { approval: Approval }) {
  const { t } = useTranslation()
  const question = openQuestion(approval)
  const allows = activeStep(approval)?.isInvoiceException
  return (
    <>
      {approval.isInvoiceException && (
        <Alert className="form-message" type="warning" showIcon title={t('approvals.noReceipt')} description={
          <>
            <bdi className="long-text">{approval.invoiceExceptionReason}</bdi>
            {approval.stepId && <p>{t(allows ? 'approvals.youAllow' : 'approvals.othersAllow')}</p>}
          </>
        } />
      )}
      {approval.duplicateSuspected && (
        <Alert className="form-message" type="warning" showIcon title={t('approvals.sameReceipt')} description={
          <>
            {t('approvals.sameReceiptHelp')}
            <ul className="same-receipts">
              {approval.sameReceipts.map((same) => (
                <li key={same.requestNo}>
                  <bdi>{same.requestNo}</bdi>
                  {same.totalAmount !== null && <> · <bdi>{formatMoney(same.totalAmount)}</bdi></>}
                  {same.expenseDate && <> · <bdi>{formatDate(same.expenseDate)}</bdi></>}
                  {' · '}{t(`requestStatus.${same.status}`)}
                </li>
              ))}
            </ul>
          </>
        } />
      )}
      {question && (
        <Alert className="form-message" type="info" showIcon title={t('approvals.waitsForAnswer')}
          description={<bdi className="long-text">{question.remarks}</bdi>} />
      )}
    </>
  )
}

const choices = ['CompanyCost', 'EmployeeLiability', 'UnderInvestigation'] as const

/** Who pays the traffic fine. It comes before approving. */
function FineForm({ approval, busy, send }: { approval: Approval; busy: boolean; send: Send }) {
  const { t } = useTranslation()
  const decided = choices.find((choice) => choice === approval.fineLiability)
  const [choice, setChoice] = useState(decided)
  const [reason, setReason] = useState('')
  return (
    <section className="question fine" aria-labelledby="fine">
      <Typography.Title level={2} className="drawer-heading" id="fine">{t('approvals.whoPays')}</Typography.Title>
      {approval.fineLiability === 'EmployeeLiability' && (
        <Alert className="form-message" type="warning" showIcon
          title={t('error.fine_of_employee.title')} description={t('error.fine_of_employee.text')} />
      )}
      <Radio.Group
        size="large" disabled={busy} value={choice} onChange={(event) => setChoice(event.target.value as typeof choice)}
        options={choices.map((value) => ({ value, label: t(`fineLiability.${value}`) }))}
      />
      <label htmlFor="fine-reason">{t('approvals.fineReason')}</label>
      <Input.TextArea id="fine-reason" size="large" rows={2} maxLength={1000} dir="auto" disabled={busy} value={reason}
        onChange={(event) => setReason(event.target.value)} />
      <Button
        size="large" disabled={busy || !choice || !reason.trim()}
        onClick={() => void send({ action: 'DecideFine', fineLiability: choice, remarks: reason }).then((saved) => saved && setReason(''))}
      >
        {t('approvals.saveFine')}
      </Button>
    </section>
  )
}

function Steps({ approval: { steps } }: { approval: Approval }) {
  const { t } = useTranslation()
  return (
    <section className="decisions" aria-labelledby="steps">
      <Typography.Title level={2} className="drawer-heading" id="steps">{t('approvals.steps')}</Typography.Title>
      <ul>
        {steps.map(({ stepOrder, state, approvers }, index) => (
          <li key={stepOrder}>
            {index + 1}. <bdi>{approvers.join(t('list.comma'))}</bdi>{' '}
            <StatusTag look={stepLooks[state]} label={t(`approvals.step.${state}`)} />
          </li>
        ))}
      </ul>
    </section>
  )
}

function ReasonDialog({ action, busy, error, onCancel, send }: {
  action: WithReason
  busy: boolean
  error?: ApiError
  onCancel: () => void
  send: Send
}) {
  const { t } = useTranslation()
  const [reason, setReason] = useState('')
  return (
    <Modal
      open title={t(`approvals.reason.${action}.title`)} mask={{ closable: false }} onCancel={onCancel}
      okText={t(`approvals.reason.${action}.ok`)} cancelText={t('form.cancel')} confirmLoading={busy}
      okButtonProps={{ size: 'large', danger: action === 'Reject', disabled: !reason.trim() }}
      cancelButtonProps={{ size: 'large' }}
      onOk={() => void send({ action, remarks: reason })}
    >
      {error && <ErrorAlert error={error} />}
      <label htmlFor="reason">{t(`approvals.reason.${action}.label`)}</label>
      <Input.TextArea id="reason" autoFocus size="large" rows={4} maxLength={1000} dir="auto" value={reason}
        onChange={(event) => setReason(event.target.value)} />
    </Modal>
  )
}
