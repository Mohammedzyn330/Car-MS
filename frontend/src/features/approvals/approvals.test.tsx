import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import i18n from '../../i18n'
import { clickButton } from '../../test/clickButton'

const category = { id: 1, nameEn: 'Diesel', nameAr: 'ديزل' }
const item = {
  requestId: 4, requestNo: 'REQ-2026-000007', status: 'Submitted', requestType: 'Reimbursement', requester: 'Omar Ali',
  vehicle: '1234 ABC', category, totalAmount: 230, sentAt: '2026-01-02T22:30:00Z', duplicateSuspected: true,
  isInvoiceException: true, fineLiability: null, waitsForAnswer: true, myAction: null, myActionAt: null,
}
const step = {
  stepOrder: 1, state: 'Active', approvers: ['Sara Saleh'], isInvoiceException: false, isFineDecision: false,
}
const approval = {
  requestId: 4, requestNo: 'REQ-2026-000007', status: 'Submitted', requester: 'Omar Ali', stepId: 11, steps: [step],
  decisions: [], isInvoiceException: false, invoiceExceptionReason: null, fineLiability: null,
  content: {
    requestType: 'Reimbursement', vehicle: { id: 2, name: '1234 ABC · Toyota Hilux' }, category, expenseDate: '2026-01-02',
    totalAmount: 230, hasVat: true, vatRate: 15, taxableAmount: 200, vatAmount: 30, odometer: null, supplierName: 'Shell',
    invoiceNumber: '77', invoiceDate: null, remarks: 'Trip to the site', sentAt: '2026-01-02T22:30:00Z',
  },
  attachments: [
    { id: 9, kind: 'Invoice', fileName: 'bill.jpg', isImage: true },
    { id: 10, kind: 'Support', fileName: 'more.pdf', isImage: false },
  ],
  duplicateSuspected: false, sameReceipts: [], earlierVersions: [],
}

function stubApi(detail: object = approval, answers: Response[] = []) {
  const sent: { path: string; body: unknown }[] = []
  const pages: Record<string, unknown> = {
    '/api/auth/session': {
      email: 'a@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false,
      permissions: ['expense.approve'],
    },
    '/api/approvals': [item],
    '/api/approvals/4': detail,
    '/api/approvals/decided?page=1': {
      total: 1, items: [{ ...item, status: 'Approved', myAction: 'Approve', myActionAt: '2026-01-03T10:00:00Z' }],
    },
  }
  vi.stubGlobal('fetch', (path: string, init: RequestInit) => {
    if (init.method === 'GET') return Promise.resolve(Response.json(pages[path]))
    sent.push({ path, body: JSON.parse(String(init.body)) as unknown })
    return Promise.resolve(answers.shift() ?? Response.json(detail))
  })
  return sent
}

const open = (path = '/to-approve') => {
  window.history.replaceState(null, '', path)
  render(<App />)
}

const openFirst = async () => {
  open()
  await clickButton(/Check$/)
  return screen.findByRole('dialog')
}

const dialog = async (title: string) => (await screen.findAllByText(title))[0].closest<HTMLElement>('.ant-modal')!

describe('requests to approve', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('shows on the home page how many requests wait', async () => {
    stubApi()
    open('/')

    expect(await screen.findByText('1 waiting')).toBeInTheDocument()
  })

  it('lists what waits with its warnings, and what was decided before', async () => {
    stubApi()
    open()

    expect(await screen.findByText('Omar Ali')).toBeInTheDocument()
    expect(screen.getByText('Waiting for you (1)')).toBeInTheDocument()
    expect(screen.getByText('SAR 230.00')).toBeInTheDocument()
    expect(screen.getByText('03/01/2026, 01:30')).toBeInTheDocument()
    for (const warning of ['No receipt', 'Receipt sent before?', 'Waiting for an answer']) {
      expect(screen.getByText(warning)).toBeInTheDocument()
    }

    fireEvent.click(screen.getByText('Decided by you'))
    expect(await screen.findByText('You:')).toBeInTheDocument()
    expect(screen.getAllByText('Approved')).toHaveLength(2)
  })

  it('shows the receipt and the facts, and approves with one tap', async () => {
    const sent = stubApi()
    const drawer = await openFirst()

    expect(await within(drawer).findByRole('img', { name: 'Receipt: bill.jpg' }))
      .toHaveAttribute('src', '/api/approvals/4/attachments/9')
    expect(within(drawer).getByRole('link', { name: /more\.pdf/ })).toHaveAttribute('href', '/api/approvals/4/attachments/10')
    expect(within(drawer).getByText('Trip to the site')).toBeInTheDocument()
    expect(within(drawer).getByText('SAR 30.00')).toBeInTheDocument()
    expect(within(drawer).getByText('Sara Saleh')).toBeInTheDocument()

    await clickButton(/Approve$/)

    await waitFor(() => expect(sent).toEqual([
      { path: '/api/approvals/4/decisions', body: { action: 'Approve', stepId: 11 } },
    ]))
  })

  it.each([
    [/Reject$/, 'Reject this request?', 'Reject', 'Reject'],
    [/Send back$/, 'Send back to correct', 'Send back', 'RequestCorrection'],
    [/Ask a question$/, 'Ask a question', 'Send question', 'RequestInformation'],
  ])('needs a reason for %s', async (button, title, ok, action) => {
    const sent = stubApi()
    await openFirst()
    await clickButton(button)
    await screen.findByRole('textbox')
    const modal = document.querySelector<HTMLElement>('.ant-modal')!
    expect(within(modal).getByText(title)).toBeInTheDocument()
    expect(within(modal).getByRole('button', { name: ok })).toBeDisabled()

    fireEvent.change(within(modal).getByRole('textbox'), { target: { value: 'Not readable' } })
    fireEvent.click(within(modal).getByRole('button', { name: ok }))

    await waitFor(() => expect(sent.map(({ body }) => body)).toEqual([{ action, remarks: 'Not readable', stepId: 11 }]))
  })

  it('keeps the reason when it could not be sent', async () => {
    stubApi(approval, [Response.json({ code: 'server_error' }, { status: 500 })])
    await openFirst()
    await clickButton(/Reject$/)
    const modal = await dialog('Reject this request?')
    fireEvent.change(within(modal).getByRole('textbox'), { target: { value: 'Private trip' } })
    fireEvent.click(within(modal).getByRole('button', { name: 'Reject' }))

    expect(await within(modal).findByRole('alert')).toBeInTheDocument()
    expect(within(modal).getByRole('textbox')).toHaveValue('Private trip')
  })

  it('says that approving allows the missing receipt, and names the request with the same receipt', async () => {
    stubApi({
      ...approval, attachments: [], isInvoiceException: true, invoiceExceptionReason: 'No paper', duplicateSuspected: true,
      steps: [{ ...step, isInvoiceException: true }],
      sameReceipts: [{ requestNo: 'REQ-2026-000003', status: 'Approved', expenseDate: '2026-01-01', totalAmount: 230 }],
    })
    await openFirst()

    expect(await screen.findByText('When you approve, you also allow the missing receipt.')).toBeInTheDocument()
    expect(screen.getAllByText('No paper').length).toBeGreaterThan(0)
    expect(screen.getByText('REQ-2026-000003')).toBeInTheDocument()
  })

  it('approves a fine only after it is decided that the company pays', async () => {
    const fine = { ...approval, fineLiability: 'Undecided', steps: [{ ...step, isFineDecision: true }] }
    const sent = stubApi(fine, [Response.json({ ...fine, fineLiability: 'CompanyCost' })])
    await openFirst()
    expect(await screen.findByRole('button', { name: /Approve$/ })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Save this decision' })).toBeDisabled()

    fireEvent.click(screen.getByRole('radio', { name: 'The company pays' }))
    fireEvent.change(screen.getByLabelText('Why?'), { target: { value: 'The sign was covered' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save this decision' }))

    await waitFor(() => expect(screen.getByRole('button', { name: /Approve$/ })).toBeEnabled())
    expect(sent[0].body).toEqual({
      action: 'DecideFine', fineLiability: 'CompanyCost', remarks: 'The sign was covered', stepId: 11,
    })
  })

  it('offers nothing to decide when it does not wait for this user', async () => {
    stubApi({ ...approval, status: 'Approved', stepId: null, steps: [{ ...step, state: 'Approved' }] })
    await openFirst()

    expect(await screen.findByText('Trip to the site')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Approve$|Reject$/ })).not.toBeInTheDocument()
  })
})
