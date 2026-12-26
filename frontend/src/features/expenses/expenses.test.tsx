import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import i18n from '../../i18n'
import { clickButton } from '../../test/clickButton'

const draft = {
  id: 3, requestNo: null, requestType: 'Reimbursement', status: 'Draft', vehicle: null, category: null, expenseDate: null, totalAmount: null, hasVat: false, odometer: null,
  vatRate: null, taxableAmount: null, vatAmount: null,
  supplier: null, supplierName: null, remarks: null, attachments: [], createdAt: '2026-01-02T10:00:00Z',
  submittedAt: null, rowVersion: 'AAE=', invoiceNumber: null, invoiceDate: null, duplicateSuspected: false, decisions: [],
}
const sent = {
  ...draft, duplicateSuspected: true, id: 4, requestNo: 'REQ-2026-000007', status: 'Submitted', category: { id: 1, nameEn: 'Diesel', nameAr: 'ديزل' }, totalAmount: 230.5,
  expenseDate: '2026-01-02', hasVat: true, vatRate: 15, taxableAmount: 200.43, vatAmount: 30.07, remarks: 'Trip to the site', attachments: [{ id: 9, kind: 'Invoice', fileName: 'bill.pdf' }],
}

/** Answers by address, and remembers what was saved. */
function stubApi(requests: object[], categories: object[] = [], refusal?: object) {
  const saved: { path: string; method: string; body: unknown }[] = []
  const lists: Record<string, unknown> = {
    '/api/auth/session': {
      email: 'a@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false,
      permissions: ['expense.create', 'expense.view.own'],
    },
    '/api/expense-requests': requests,
    '/api/expense-requests/choices': { vehicles: [{ id: 2, name: '1234 ABC · Toyota Hilux' }], categories, suppliers: [], advancesOpen: false, advanceMaxAmount: null },
  }
  vi.stubGlobal('fetch', (address: string, init: RequestInit) => {
    const path = address.split('?')[0]
    if (init.method !== 'GET') {
      const body = init.body instanceof FormData ? init.body : (JSON.parse(String(init.body)) as unknown)
      saved.push({ path, method: init.method ?? '', body })
      if (refusal && path.endsWith('/submit')) return Promise.resolve(Response.json(refusal, { status: 409 }))
      return Promise.resolve(Response.json(draft))
    }
    return Promise.resolve(Response.json(lists[path] ?? []))
  })
  return saved
}

const open = () => {
  window.history.replaceState(null, '', '/my-requests')
  render(<App />)
}

describe('my requests', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('shows each request with its status in words and its amount', async () => {
    stubApi([draft, sent])
    open()

    expect(await screen.findByText('Not sent yet')).toBeInTheDocument()
    expect(screen.getByText('Sent')).toBeInTheDocument()
    expect(screen.getByText('SAR 230.50')).toBeInTheDocument()
    expect(screen.getByText('REQ-2026-000007')).toBeInTheDocument()
    expect(screen.getByText('No amount yet')).toBeInTheDocument()
  })

  it('shows a sent request without anything to change', async () => {
    stubApi([sent])
    open()

    fireEvent.click(await screen.findByRole('button', { name: /View/ }))

    const drawer = await screen.findByRole('dialog')
    expect(within(drawer).getByText('Trip to the site')).toBeInTheDocument()
    expect(within(drawer).getByText(/was sent before/)).toBeInTheDocument()
    expect(within(drawer).getByText('VAT (15%)')).toBeInTheDocument()
    expect(within(drawer).getByText('SAR 30.07')).toBeInTheDocument()
    expect(within(drawer).getByRole('link', { name: /bill\.pdf/ })).toHaveAttribute('href', '/api/expense-requests/4/attachments/9')
    expect(within(drawer).queryByRole('button', { name: /Save for later|Remove|Delete/ })).not.toBeInTheDocument()
  })

  it('shows what the approvers decided and why, and counts every sent request as sent', async () => {
    const decision = { by: 'Omar Ali', at: '2026-01-03T10:00:00Z', remarks: null }
    stubApi([draft, sent, {
      ...sent, id: 5, status: 'Rejected', totalAmount: 99, duplicateSuspected: false,
      decisions: [
        { ...decision, action: 'RequestInformation', remarks: 'Which trip?' },
        { ...decision, action: 'Reject', remarks: 'Private trip', at: '2026-01-04T10:00:00Z' },
      ],
    }])
    open()
    expect(await screen.findByText('Rejected')).toBeInTheDocument()

    fireEvent.click(screen.getByText('Sent (2)'))
    expect(screen.queryByText('No amount yet')).not.toBeInTheDocument()
    fireEvent.click(screen.getAllByRole('button', { name: /View/ })[1])

    const decisions = await screen.findByRole('region', { name: 'Decisions' })
    const items = within(decisions).getAllByRole('listitem')
    expect(items[0]).toHaveTextContent(/Rejected.*Private trip.*Omar Ali · 04\/01\/2026, 13:00/)
    expect(items[1]).toHaveTextContent(/Asked for information.*Which trip\?/)
  })

  it('shows only the requests of the chosen status', async () => {
    stubApi([draft, sent])
    open()
    await screen.findByText('SAR 230.50')

    fireEvent.click(screen.getByText('Not sent yet (1)'))

    expect(screen.queryByText('SAR 230.50')).not.toBeInTheDocument()
    expect(screen.getByText('No amount yet')).toBeInTheDocument()
  })

  it('leads through three steps and offers Send only on the last', async () => {
    const saved = stubApi([])
    open()
    await clickButton(/New expense/)
    await screen.findByText('Step 1 of 3: Receipt')
    expect(screen.queryByRole('button', { name: /Send$/ })).not.toBeInTheDocument()

    await clickButton(/Next/)
    await screen.findByText('Step 2 of 3: Amount')
    await clickButton(/Next/)

    await screen.findByText('Step 3 of 3: Check and send')
    expect(saved).toHaveLength(1)
    expect(screen.getByRole('button', { name: /Send$/ })).toBeInTheDocument()
  })

  it('saves a draft with nothing filled in', async () => {
    const saved = stubApi([])
    open()
    await clickButton(/New expense/)
    await screen.findByLabelText('What was it for?')

    await clickButton(/Save for later/)

    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({ path: '/api/expense-requests', method: 'POST', body: { hasVat: false } })
  })

  it('asks for an advance without a receipt or VAT, and says when advances are closed', async () => {
    const saved = stubApi([])
    open()
    await clickButton(/Ask for an advance/)

    expect(await screen.findByLabelText('Day you expect to pay')).toBeInTheDocument()
    expect(screen.getByText(/Advances are not open yet/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Choose receipt file/ })).not.toBeInTheDocument()
    expect(screen.queryByText('The receipt has VAT')).not.toBeInTheDocument()
    await clickButton(/Save for later/)

    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({ body: { requestType: 'Advance' } })
  })

  it('asks for a price quote when the category needs one, and leads back to it', async () => {
    const tyres = {
      id: 1, nameEn: 'Tyres', nameAr: 'إطارات', groupNameEn: null, groupNameAr: null, vatByDefault: true,
      requiresSupplier: false, advanceNeedsQuotation: true,
    }
    stubApi(
      [{ ...draft, requestType: 'Advance', category: { id: 1, nameEn: 'Tyres', nameAr: 'إطارات' } }], [tyres],
      { code: 'quotation_needed', field: 'quotation' },
    )
    open()
    await clickButton(/Continue/)
    expect(await screen.findByText(/This category needs a price quote. Add it in step 1/)).toBeInTheDocument()

    await clickButton(/Next/)
    await clickButton(/Next/)
    await screen.findByText('Step 3 of 3: Check and send')
    await clickButton(/Send$/)
    fireEvent.click(await within((await screen.findAllByText('Send this request?'))[0].closest<HTMLElement>('.ant-modal')!).findByRole('button', { name: 'Send' }))

    expect(await screen.findByText('The price quote is missing')).toBeInTheDocument()
    expect(screen.getByText('Step 1 of 3: Price quote')).toBeInTheDocument()
  })

  it('saves the draft first when a receipt is chosen', async () => {
    const saved = stubApi([])
    open()
    await clickButton(/New expense/)

    fireEvent.change(await screen.findByLabelText('Choose receipt file', { selector: 'input' }), {
      target: { files: [new File(['%PDF-'], 'bill.pdf', { type: 'application/pdf' })] },
    })

    await waitFor(() => expect(saved).toHaveLength(2))
    expect(saved.map((call) => call.path)).toEqual(['/api/expense-requests', '/api/expense-requests/3/attachments'])
  })
})
