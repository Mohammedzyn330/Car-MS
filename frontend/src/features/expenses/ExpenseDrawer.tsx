import {
  ArrowLeftOutlined, ArrowRightOutlined, CameraOutlined, DeleteOutlined, PaperClipOutlined, SaveOutlined, SendOutlined, UploadOutlined,
} from '@ant-design/icons'
import { Alert, App, Button, Drawer, Form, Input, Select, Spin, Typography } from 'antd'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { DateField } from '../../components/DateField'
import { companyToday, formatDate, formatMoment } from '../../components/dates'
import { ErrorResult } from '../../components/ErrorResult'
import { Field, NumberField, SwitchField, TextField } from '../../components/fields'
import { StatusTag } from '../../components/StatusTag'
import { FileButton } from '../../components/FileButton'
import { useLoad } from '../../hooks/useLoad'
import { toApiError, type ApiError } from '../../services/apiClient'
import {
  attachFile, attachmentUrl, deleteDraft, listEarlierVersions, loadChoices, openQuestion, removeAttachment, saveDraft,
  sendAnswer, submitRequest,
  type Attachment, type ExpenseChoices, type ExpenseInput, type ExpenseRequest, type RequestType,
} from '../../services/expenses'
import { toReference } from '../../services/pickLists'
import { formatMoney } from './money'

const actionLooks = {
  Approve: 'good', Reject: 'bad', RequestCorrection: 'info', RequestInformation: 'waiting',
  ProvideInformation: 'info', Resubmit: 'info', DecideFine: 'info',
} as const

interface Props {
  type: RequestType
  /** Nothing for a new request. */
  request?: ExpenseRequest
  onClose: () => void
}

export function ExpenseDrawer({ type, request, onClose }: Props) {
  const { t } = useTranslation()
  const advance = type === 'Advance'
  const title = t(
    request
      ? advance ? 'expenses.advanceRequest' : 'expenses.request'
      : advance ? 'expenses.addAdvance' : 'expenses.add',
  )

  if (request && request.status !== 'Draft' && request.status !== 'CorrectionRequired') {
    return (
      <Drawer open size={560} title={title} onClose={onClose}>
        <Sent sent={request} onClose={onClose} />
      </Drawer>
    )
  }
  return <DraftForm type={type} title={title} request={request} onClose={onClose} />
}

/** A request that was sent is only shown. */
function Sent({ sent, onClose }: { sent: ExpenseRequest; onClose: () => void }) {
  const { t } = useTranslation()
  const [request, setRequest] = useState(sent)
  return (
    <>
      {openQuestion(request) && <Answer request={request} onChange={setRequest} onSent={onClose} />}
      {request.duplicateSuspected && (
        <Alert className="form-message" type="warning" showIcon title={t('expenses.duplicate')} />
      )}
      <Decisions request={request} />
      <Details request={request} />
      <Attachments request={request} />
      {request.currentVersion > 1 && <EarlierVersions id={request.id} />}
    </>
  )
}

/** The question of an approver, with room for the answer. */
function Answer({ request, onChange, onSent }: {
  request: ExpenseRequest
  onChange: (request: ExpenseRequest) => void
  onSent: () => void
}) {
  const { t } = useTranslation()
  const { message } = App.useApp()
  const [text, setText] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError>()

  const send = async () => {
    setBusy(true)
    setError(undefined)
    try {
      await sendAnswer(request.id, text)
      void message.success(t('expenses.answered'))
      onSent()
    } catch (caught) {
      setError(toApiError(caught))
      setBusy(false)
    }
  }

  return (
    <section className="question" aria-label={t('expenses.question')}>
      {error && (
        <Alert className="form-message" type="error" showIcon
          title={t(`error.${error.code}.title`)} description={t(`error.${error.code}.text`)} />
      )}
      <Alert className="form-message" type="info" showIcon title={t('expenses.question')}
        description={<bdi className="long-text">{openQuestion(request)?.remarks}</bdi>} />
      <label htmlFor="answer">{t('expenses.answer')}</label>
      <Input.TextArea id="answer" size="large" rows={3} maxLength={1000} dir="auto" disabled={busy} value={text}
        onChange={(event) => setText(event.target.value)} />
      <p className="secondary">{t('expenses.answerHelp')}</p>
      <div className="receipt-buttons">
        <FileButton icon={<UploadOutlined />} accept="image/jpeg,image/png,application/pdf" label={t('expenses.addOther')}
          onFile={async (file) => onChange(await attachFile(request.id, 'Support', file))} />
        <Button type="primary" icon={<SendOutlined />} loading={busy} disabled={!text.trim()} onClick={() => void send()}>
          {t('expenses.sendAnswer')}
        </Button>
      </div>
    </section>
  )
}

function EarlierVersions({ id }: { id: number }) {
  const { t, i18n } = useTranslation()
  const { data, error, reload } = useLoad(useCallback(() => listEarlierVersions(id), [id]))
  return (
    <section className="decisions" aria-labelledby="earlier">
      <Typography.Title level={2} className="drawer-heading" id="earlier">{t('expenses.earlier')}</Typography.Title>
      {error && <ErrorResult error={error} onRetry={reload} />}
      <ul>
        {data?.map((version) => (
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

/** What the approvers said, newest first, because that is what the employee has to know. */
function Decisions({ request }: { request: ExpenseRequest }) {
  const { t } = useTranslation()
  if (request.decisions.length === 0) return null
  return (
    <section className="decisions" aria-labelledby="decisions">
      <Typography.Title level={2} className="drawer-heading" id="decisions">{t('expenses.decisions')}</Typography.Title>
      <ul>
        {request.decisions.toReversed().map(({ action, by, remarks, at, fineLiability }) => (
          <li key={at}>
            <StatusTag look={actionLooks[action]} label={t(`approvalAction.${action}`)} />
            {fineLiability && <p><strong>{t(`fineLiability.${fineLiability}`)}</strong></p>}
            {remarks && <p className="long-text"><bdi>{remarks}</bdi></p>}
            <div className="secondary"><bdi>{by}</bdi> · <bdi>{formatMoment(at)}</bdi></div>
          </li>
        ))}
      </ul>
    </section>
  )
}

/** What the server has, in words. */
function Details({ request, withoutRemarks }: { request: ExpenseRequest; withoutRemarks?: boolean }) {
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
    [t(advance ? 'expenses.expectedDate' : 'expenses.date'), request.expenseDate && formatDate(request.expenseDate)],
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

function Attachments({ request, onRemove }: { request: ExpenseRequest; onRemove?: (file: Attachment) => void }) {
  const { t } = useTranslation()
  return (
    <ul className="attachments">
      {request.attachments.map((file) => (
        <li key={file.id}>
          <Button icon={<PaperClipOutlined />} href={attachmentUrl(request.id, file.id)} download>
            <bdi>{file.fileName}</bdi>
          </Button>
          <span className="secondary">{t(`attachmentKind.${file.kind}`)}</span>
          {onRemove && (
            <Button icon={<DeleteOutlined />} onClick={() => onRemove(file)}>
              {t('expenses.removeFile')}
            </Button>
          )}
        </li>
      ))}
    </ul>
  )
}

function DraftForm({ type, title, request, onClose }: Props & { title: string }) {
  const advance = type === 'Advance'
  const correction = request?.status === 'CorrectionRequired'
    ? request.decisions.findLast(({ action }) => action === 'RequestCorrection')
    : undefined
  const { t, i18n } = useTranslation()
  const { message, modal } = App.useApp()
  const [form] = Form.useForm<ExpenseInput>()
  const [draft, setDraft] = useState(request)
  const [busy, setBusy] = useState(false)
  const [step, setStep] = useState(0)
  const [error, setError] = useState<ApiError>()
  const choices = useLoad(loadChoices)
  const categoryId = Form.useWatch('categoryId', form)
  const supplierId = Form.useWatch('supplierId', form)
  const noReceipt = Form.useWatch('isInvoiceException', form) === true
  const chosenCategory = choices.data?.categories.find((category) => category.id === categoryId)
  const needsSupplier = chosenCategory?.requiresSupplier
  const quotationMissing = advance && chosenCategory?.advanceNeedsQuotation === true
    && !draft?.attachments.some((file) => file.kind === 'Support')

  const show = (caught: unknown) => {
    const refused = toApiError(caught)
    const { field } = refused.details
    const name = Object.keys(form.getFieldsValue()).find((key) => key === field) as keyof ExpenseInput | undefined
    if (name) {
      form.setFields([{ name, errors: [t(`error.${refused.code}.text`)] }])
      showField(name)
    } else {
      if (field === 'invoice' || field === 'quotation') setStep(0)
      setError(refused)
    }
  }

  /** The field may be on another step than the one on the screen. */
  const showField = (name: keyof ExpenseInput) => {
    setStep(stepOf(name))
    requestAnimationFrame(() => form.scrollToField(name, { block: 'center' }))
  }

  /** Saves what is on the screen, and returns the draft as the server has it now. */
  const save = async () => {
    await form.validateFields()
    const saved = await saveDraft({ ...form.getFieldsValue(), requestType: type }, draft)
    setDraft(saved)
    return saved
  }

  const run = async (action: () => Promise<void>) => {
    setBusy(true)
    setError(undefined)
    try {
      await action()
    } catch (caught) {
      // A field the form itself refused already shows why.
      if (typeof caught === 'object' && caught !== null && 'errorFields' in caught) {
        const [first] = (caught as { errorFields: { name: (keyof ExpenseInput)[] }[] }).errorFields
        if (first) showField(first.name[0])
      } else show(caught)
    } finally {
      setBusy(false)
    }
  }

  /** The last step shows what the server worked out, such as the VAT, so the draft is saved first. */
  const next = () => {
    setError(undefined)
    if (step === 0) setStep(1)
    else void run(async () => {
      await save()
      setStep(2)
    })
  }

  const keep = () =>
    run(async () => {
      await save()
      void message.success(t('form.saved'))
      onClose()
    })

  const send = () =>
    modal.confirm({
      title: t('expenses.sendTitle'),
      content: t('expenses.sendText'),
      okText: t('expenses.send'),
      cancelText: t('form.cancel'),
      onOk: () =>
        run(async () => {
          const sent = await submitRequest(await save())
          if (sent.duplicateSuspected) void message.warning(t('expenses.duplicate'), 8)
          else void message.success(t('expenses.sent'))
          onClose()
        }),
    })

  const remove = () =>
    modal.confirm({
      title: t('expenses.deleteTitle'),
      content: t('expenses.deleteText'),
      okText: t('expenses.delete'),
      okButtonProps: { danger: true },
      cancelText: t('form.cancel'),
      onOk: () =>
        run(async () => {
          if (draft) await deleteDraft(draft)
          onClose()
        }),
    })

  /** A file belongs to a saved request, so the draft is saved first. */
  const attach = async (kind: Attachment['kind'], file: File) => {
    setBusy(true)
    try {
      const saved = await save()
      setDraft(await attachFile(saved.id, kind, file))
      setError(undefined)
    } finally {
      setBusy(false)
    }
  }

  const advanceHelp = (max: number | null) =>
    max === null ? t('expenses.advanceAmountHelp') : t('expenses.advanceMaxHelp', { amount: formatMoney(max) })

  const hasReceipt = draft?.attachments.some((file) => file.kind === 'Invoice') === true
  /** The form asks for these only when there is a receipt to read them from. */
  const receiptFields = !advance && (hasReceipt || !noReceipt)

  return (
    <Drawer
      open
      title={title}
      size={560}
      mask={{ closable: false }}
      onClose={onClose}
      footer={
        <div className="form-footer request-actions">
          {draft?.status === 'Draft' && (
            <Button size="large" danger icon={<DeleteOutlined />} disabled={busy} onClick={remove}>
              {t('expenses.delete')}
            </Button>
          )}
          <Button size="large" icon={<SaveOutlined />} disabled={busy || !choices.data} onClick={() => void keep()}>
            {t('expenses.saveDraft')}
          </Button>
          {step > 0 && (
            <Button size="large" icon={<ArrowLeftOutlined className="turns-with-language" />} disabled={busy}
              onClick={() => setStep(step - 1)}>
              {t('expenses.back')}
            </Button>
          )}
          {step < 2 ? (
            <Button size="large" type="primary" icon={<ArrowRightOutlined className="turns-with-language" />}
              loading={busy} disabled={!choices.data} onClick={next}>
              {t('expenses.next')}
            </Button>
          ) : (
            <Button size="large" type="primary" icon={<SendOutlined />} loading={busy} onClick={send}>
              {t('expenses.send')}
            </Button>
          )}
        </div>
      }
    >
      {error && (
        <Alert
          className="form-message" type="error" showIcon
          title={t(`error.${error.code}.title`)} description={t(`error.${error.code}.text`)}
        />
      )}
      {correction && (
        <Alert
          className="form-message" type="warning" showIcon title={t('expenses.correctTitle')}
          description={
            <>
              <strong className="long-text"><bdi>{correction.remarks}</bdi></strong>
              <p>{t('expenses.correctHelp')}</p>
            </>
          }
        />
      )}
      {choices.error && <ErrorResult error={choices.error} onRetry={choices.reload} />}
      {choices.loading && !choices.data && <Spin />}
      {advance && choices.data && !choices.data.advancesOpen && (
        <Alert className="form-message" type="warning" showIcon title={t('expenses.advancesClosed')} />
      )}
      {choices.data && (
        <Form<ExpenseInput>
          form={form}
          layout="vertical"
          size="large"
          disabled={busy}
          initialValues={toInput(request)}
          onValuesChange={(changed: Partial<ExpenseInput>) => {
            form.setFields(Object.keys(changed).map((name) => ({ name: name as keyof ExpenseInput, errors: [] })))
            const category = choices.data?.categories.find((item) => item.id === changed.categoryId)
            if (category && !advance) form.setFieldValue('hasVat', category.vatByDefault)
          }}
        >
          <p className="step-title" aria-live="polite">
            {t('expenses.step', { step: step + 1, name: t(`expenses.${stepNames(advance)[step]}`) })}
          </p>
          <div hidden={step !== 0}>
          <Typography.Title level={2} className="receipt-title">
            {t(advance ? 'expenses.quotation' : 'expenses.receipt')}
          </Typography.Title>
          <p className="secondary">{t(advance ? 'expenses.quotationHelp' : 'expenses.receiptHelp')}</p>
          {draft && <Attachments request={draft} onRemove={(file) => void run(async () => {
            setDraft(await removeAttachment(draft.id, file.id))
          })} />}
          <div className="receipt-buttons">
            {!advance && hasCamera() && (
              <FileButton
                camera type={hasReceipt ? undefined : 'primary'} icon={<CameraOutlined />} accept="image/jpeg,image/png"
                label={t('expenses.takePhoto')} onFile={(file) => attach('Invoice', file)}
              />
            )}
            {!advance && (
              <FileButton
                type={hasReceipt || hasCamera() ? undefined : 'primary'} icon={<PaperClipOutlined />}
                accept="image/jpeg,image/png,application/pdf"
                label={t('expenses.addReceipt')} onFile={(file) => attach('Invoice', file)}
              />
            )}
            <FileButton
              icon={<UploadOutlined />} accept="image/jpeg,image/png,application/pdf"
              label={t(advance ? 'expenses.addQuotation' : 'expenses.addOther')}
              onFile={(file) => attach('Support', file)}
            />
          </div>
          {!advance && !hasReceipt && (
            <>
              <SwitchField name="isInvoiceException" label={t('expenses.noReceipt')} help={t('expenses.noReceiptHelp')} />
              {noReceipt && (
                <Field name="invoiceExceptionReason" label={t('expenses.noReceiptReason')}>
                  <Input.TextArea maxLength={500} rows={2} dir="auto" />
                </Field>
              )}
            </>
          )}
          {choices.data.vehicles.length === 0 && (
            <Alert className="form-message" type="warning" showIcon title={t('expenses.noVehicle')} />
          )}
          <Field name="vehicleId" label={t('expenses.vehicle')}>
            <Select
              placeholder={t('form.choose')}
              options={choices.data.vehicles.map(({ id, name }) => ({ value: id, label: <bdi>{name}</bdi> }))}
            />
          </Field>
          <DateField
            name="expenseDate" label={t(advance ? 'expenses.expectedDate' : 'expenses.date')}
            min={advance ? companyToday() : undefined} max={advance ? undefined : companyToday()}
          />
          </div>
          <div hidden={step !== 1}>
          <Field
            name="categoryId" label={t('expenses.category')}
            help={quotationMissing ? t('expenses.quotationNeeded') : undefined}
          >
            <Select
              placeholder={t('form.choose')} options={categoryOptions(choices.data, i18n.language)}
              showSearch optionFilterProp="label"
            />
          </Field>
          <NumberField
            name="totalAmount" label={t(advance ? 'expenses.advanceAmount' : 'expenses.amount')}
            help={advance ? advanceHelp(choices.data.advanceMaxAmount) : t(receiptFields ? 'expenses.amountHelp' : 'expenses.paidHelp')}
            min={0.01} max={999_999_999.99} decimals={2}
          />
          {receiptFields && <SwitchField name="hasVat" label={t('expenses.hasVat')} help={t('expenses.hasVatHelp')} />}
          <Field name="supplierId" label={t(needsSupplier ? 'expenses.supplierNeeded' : 'expenses.supplier')}>
            <Select
              allowClear showSearch optionFilterProp="label" placeholder={t('form.choose')}
              options={choices.data.suppliers.map(({ id, name }) => ({ value: id, label: name }))}
            />
          </Field>
          {!supplierId && <TextField name="supplierName" label={t('expenses.supplierName')} maxLength={150} />}
          {receiptFields && (
            <>
              <TextField name="invoiceNumber" label={t('expenses.invoiceNumber')} maxLength={50} />
              <DateField name="invoiceDate" label={t('expenses.invoiceDate')} max={companyToday()} />
            </>
          )}
          <NumberField name="odometer" label={t('expenses.odometer')} min={0} max={9_999_999} />
          </div>
          <div hidden={step !== 2}>
          {draft && <Details request={draft} withoutRemarks />}
          <Field
            name="remarks" label={t(advance ? 'expenses.purpose' : 'expenses.remarks')}
            help={t(advance ? 'expenses.purposeHelp' : 'expenses.remarksHelp')}
          >
            <Input.TextArea maxLength={1000} rows={3} dir="auto" />
          </Field>
          </div>
        </Form>
      )}
    </Drawer>
  )
}

function toInput(request?: ExpenseRequest): Partial<ExpenseInput> {
  if (!request) return { hasVat: false }
  const {
    vehicle, category, supplier, expenseDate, totalAmount, hasVat, odometer, supplierName, remarks, invoiceNumber,
    invoiceDate, isInvoiceException, invoiceExceptionReason,
  } = request
  return {
    vehicleId: vehicle?.id, categoryId: category?.id, supplierId: supplier?.id,
    expenseDate, totalAmount, hasVat, odometer, supplierName, remarks, invoiceNumber, invoiceDate,
    isInvoiceException, invoiceExceptionReason,
  }
}

const stepNames = (advance: boolean) =>
  [advance ? 'stepQuotation' : 'stepReceipt', 'stepAmount', 'stepCheck'] as const

function stepOf(field: keyof ExpenseInput): number {
  if (['vehicleId', 'expenseDate', 'isInvoiceException', 'invoiceExceptionReason'].includes(field)) return 0
  return field === 'remarks' ? 2 : 1
}

/** A phone or tablet, which is touched. A computer only offers its files. */
const hasCamera = () => window.matchMedia?.('(pointer: coarse)').matches === true

/** Items are listed under the name of their group. */
function categoryOptions({ categories }: ExpenseChoices, language: string) {
  const arabic = language === 'ar'
  const options: { label: string; value?: number; options?: { label: string; value: number }[] }[] = []
  for (const category of categories) {
    const item = { value: category.id, label: arabic ? category.nameAr : category.nameEn }
    const groupName = arabic ? category.groupNameAr : category.groupNameEn
    const group = options.find((option) => option.options && option.label === groupName)
    if (!groupName) options.push(item)
    else if (group) group.options?.push(item)
    else options.push({ label: groupName, options: [item] })
  }
  return options
}
