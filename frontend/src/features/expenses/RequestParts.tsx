import { Typography } from 'antd'
import { useTranslation } from 'react-i18next'
import { formatDate, formatMoment } from '../../components/dates'
import { StatusTag } from '../../components/StatusTag'
import type { EarlierVersion, ExpenseRequest } from '../../services/expenses'
import { toReference } from '../../services/pickLists'
import { actionLooks } from './looks'
import { formatMoney } from './money'

type Decision = ExpenseRequest['decisions'][number] & { onBehalfOf?: string | null }

/** What both the employee and the approver see of a request. */
export type RequestFacts = Pick<ExpenseRequest,
  'requestNo' | 'requestType' | 'vehicle' | 'category' | 'expenseDate' | 'totalAmount' | 'hasVat' | 'vatRate'
  | 'taxableAmount' | 'vatAmount' | 'odometer' | 'supplier' | 'supplierName' | 'remarks' | 'invoiceNumber' | 'invoiceDate'
  | 'isInvoiceException' | 'invoiceExceptionReason' | 'fineLiability'>

/** Newest first, because that is what the reader has to know. */
export function Decisions({ request }: { request: { decisions: Decision[] } }) {
  const { t } = useTranslation()
  if (request.decisions.length === 0) return null
  return (
    <section className="decisions" aria-labelledby="decisions">
      <Typography.Title level={2} className="drawer-heading" id="decisions">{t('expenses.decisions')}</Typography.Title>
      <ul>
        {request.decisions.toReversed().map(({ action, by, onBehalfOf, remarks, at, fineLiability }) => (
          <li key={at}>
            <StatusTag look={actionLooks[action]} label={t(`approvalAction.${action}`)} />
            {fineLiability && <p><strong>{t(`fineLiability.${fineLiability}`)}</strong></p>}
            {remarks && <p className="long-text"><bdi>{remarks}</bdi></p>}
            <div className="secondary"><bdi>{by}</bdi> · <bdi>{formatMoment(at)}</bdi></div>
            {onBehalfOf && <div className="secondary">{t('approvals.onBehalfOf')} <bdi>{onBehalfOf}</bdi></div>}
          </li>
        ))}
      </ul>
    </section>
  )
}

/** What the server has, in words. */
export function Details({ request, withoutRemarks }: { request: RequestFacts; withoutRemarks?: boolean }) {
  const { t, i18n } = useTranslation()
  const advance = request.requestType === 'Advance'
  const money = (amount: number | null) => (amount === null ? null : formatMoney(amount))
  const rows: [string, string | null | undefined][] = [
    [t('expenses.number'), request.requestNo],
    [t('expenses.noReceiptReason'), request.invoiceExceptionReason],
    [t('expenses.fine'), request.fineLiability && t(`fineLiability.${request.fineLiability}`)],
    [t('expenses.invoiceNumber'), request.invoiceNumber],
    [t('expenses.invoiceDate'), request.invoiceDate && formatDate(request.invoiceDate)],
    [t('expenses.vehicle'), request.vehicle?.name],
    [t('expenses.category'), request.category && toReference(request.category, i18n.language).name],
    [t(advance ? 'expenses.expectedDate' : 'expenses.paidOn'), request.expenseDate && formatDate(request.expenseDate)],
    [t(advance ? 'expenses.advanceAmount' : 'expenses.amount'), request.totalAmount === null ? null : formatMoney(request.totalAmount)],
    [t('expenses.hasVat'), advance || request.isInvoiceException ? null : t(request.hasVat ? 'assignmentTypes.yes' : 'assignmentTypes.no')],
    [t('expenses.taxable'), request.vatRate === null ? null : money(request.taxableAmount)],
    [t('expenses.vat', { rate: request.vatRate }), request.vatRate === null ? null : money(request.vatAmount)],
    [t('expenses.supplier'), request.supplier?.name ?? request.supplierName],
    [t('expenses.odometer'), request.odometer?.toLocaleString('en')],
    [t(advance ? 'expenses.purpose' : 'expenses.remarks'), withoutRemarks ? null : request.remarks],
  ]

  return (
    <dl className="request-details">
      {rows.map(([label, value]) => value && (
        <div key={label}>
          <dt className="secondary">{label}</dt>
          <dd className="long-text">
            <bdi>{value}</bdi>
          </dd>
        </div>
      ))}
    </dl>
  )
}

export function EarlierList({ title, versions }: {
  title: 'expenses.earlier' | 'approvals.earlier'
  versions: EarlierVersion[]
}) {
  const { t, i18n } = useTranslation()
  return (
    <section className="decisions" aria-labelledby="earlier">
      <Typography.Title level={2} className="drawer-heading" id="earlier">{t(title)}</Typography.Title>
      <ul>
        {versions.map((version) => (
          <li key={version.versionNo}>
            <strong><bdi>{formatMoney(version.totalAmount)}</bdi></strong>
            <div><bdi>{toReference(version.category, i18n.language).name}</bdi> · <bdi>{version.vehicle}</bdi></div>
            {version.remarks && <p className="long-text"><bdi>{version.remarks}</bdi></p>}
            <div className="secondary"><bdi>{formatMoment(version.sentAt)}</bdi></div>
          </li>
        ))}
      </ul>
    </section>
  )
}
