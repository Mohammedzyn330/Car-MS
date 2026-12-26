import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import i18n from '../../i18n'

const entry = {
  id: 9, at: '2026-12-25T21:30:00Z', user: 'admin@example.test', action: 'Changed', entityType: 'Role', entityName: 'Drivers',
  oldValues: { IsActive: 'false', PermissionsRemoved: 'vehicle.view, audit.view' }, newValues: { IsActive: 'true' },
  ipAddress: '10.0.0.5', correlationId: 'abc123',
}
const entries = [
  entry,
  {
    ...entry, id: 8, user: null, action: 'SignInFailed', entityType: 'User', entityName: 'x@example.test', oldValues: {},
    newValues: { Reason: 'WrongPassword' },
  },
  {
    ...entry, id: 7, user: null, entityType: 'SystemSetting', entityName: 'Vat.Rate', oldValues: { Value: '15' },
    newValues: { Value: '5' },
  },
  {
    ...entry, id: 6, entityType: 'VendorBankDetails', entityName: 'Workshop · W1',
    oldValues: { Iban: '***7519', BankName: '***' }, newValues: { Iban: '***1234', BankName: '***' },
  },
  {
    ...entry, id: 5, action: 'Opened', entityType: 'ExpenseAttachment', entityName: 'REQ-2026-000007', oldValues: {},
    newValues: { FileId: 'bill.pdf' },
  },
]

function stubApi(permissions = ['audit.view']) {
  const asked: string[] = []
  vi.stubGlobal('fetch', (address: string) => {
    if (address.startsWith('/api/auth/session')) {
      return Promise.resolve(Response.json({
        email: 'a@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false, permissions,
      }))
    }
    asked.push(address)
    return Promise.resolve(Response.json({ items: entries, total: entries.length }))
  })
  return asked
}

const open = () => {
  window.history.replaceState(null, '', '/audit-log')
  render(<App />)
}
const row = async (text: string) => (await screen.findByText(text)).closest('tr')!

describe('activity log', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('shows who did what, in the time of the company', async () => {
    stubApi()
    open()
    const changed = within(await row('Drivers'))
    expect(changed.getByText('Changed')).toBeInTheDocument()
    expect(changed.getAllByText('26/12/2026, 00:30')[0]).toBeInTheDocument()
    expect(within(await row('x@example.test')).getAllByText('Not signed in')[0]).toBeInTheDocument()
    expect(within(await row('VAT rate (%)')).getAllByText('The system')[0]).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /edit|add/i })).not.toBeInTheDocument()
  })

  it('shows the old and the new values in words', async () => {
    stubApi()
    open()
    await userEvent.click(within(await row('Drivers')).getByRole('button', { name: /Details/ }))
    const dialog = within(await screen.findByRole('dialog'))
    expect(within(dialog.getByRole('row', { name: /^Active/ })).getAllByRole('cell').map((c) => c.textContent))
      .toEqual(['Active', 'No', 'Yes'])
    expect(dialog.getByText('See vehicles, See the audit log')).toBeInTheDocument()
    expect(dialog.getByText('10.0.0.5')).toBeInTheDocument()
  })

  it('shows only the last digits of an IBAN and that the bank name is hidden', async () => {
    stubApi()
    open()
    await userEvent.click(within(await row('Workshop · W1')).getByRole('button', { name: /Details/ }))
    const dialog = within(await screen.findByRole('dialog'))
    expect(dialog.getByText('***7519')).toBeInTheDocument()
    expect(dialog.getAllByText('Hidden')).toHaveLength(2)
  })

  it('shows who opened a receipt, and which file', async () => {
    stubApi()
    open()
    const opened = within(await row('REQ-2026-000007'))
    expect(opened.getByText('File opened')).toBeInTheDocument()
    await userEvent.click(opened.getByRole('button', { name: /details/i }))
    expect(await screen.findByText('bill.pdf')).toBeInTheDocument()
  })

  it('asks the server for one kind of event', async () => {
    const asked = stubApi()
    open()
    await row('Drivers')
    await userEvent.click(screen.getByRole('combobox', { name: 'What happened' }))
    await userEvent.click(await screen.findByTitle('Login failed'))
    await waitFor(() => expect(asked.at(-1)).toContain('action=SignInFailed'))
  })

  it('is not in the menu without the permission', async () => {
    stubApi(['vehicle.view'])
    open()
    expect((await screen.findAllByText('Vehicles'))[0]).toBeInTheDocument()
    expect(screen.queryByText('Activity log')).not.toBeInTheDocument()
  })
})
