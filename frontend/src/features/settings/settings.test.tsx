import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import i18n from '../../i18n'
import { clickButton } from '../../test/clickButton'

const group = {
  id: 1, rowVersion: 'AAE=', nameEn: 'Fuel', nameAr: 'وقود', description: null, parent: null, vatApplicableByDefault: true,
  requiresSupplier: false, advanceNeedsQuotation: false, isFine: false, policyVersion: 1, isActive: true, isGroupActive: true,
}
const item = {
  ...group, id: 2, rowVersion: 'AAI=', nameEn: 'Diesel', nameAr: 'ديزل', isGroupActive: false,
  parent: { id: 1, nameEn: 'Fuel', nameAr: 'وقود' },
}
const number = { valueType: 'Number', required: false, min: 1, max: 365, decimals: 0, rowVersion: 'AAM=' }
const settings = [
  { ...number, key: 'Vat.Rate', value: '15', required: true, min: 0, max: 100, decimals: 2 },
  { ...number, key: 'Advance.SettlementDays', value: null },
  { ...number, key: 'Approval.SeparatePayerFromApprover', valueType: 'Boolean', value: 'true', required: true },
]

/** Answers by address, and remembers what was saved. */
function stubApi(answer: () => Response) {
  const saved: { path: string; body: unknown }[] = []
  const lists: Record<string, unknown> = {
    '/api/auth/session': {
      email: 'a@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false,
      permissions: ['admin.categories.manage', 'admin.settings.manage'],
    },
    '/api/expense-categories': { items: [group, item], total: 2 },
    '/api/pick-lists/expense-category-groups': [{ id: 1, nameEn: 'Fuel', nameAr: 'وقود' }],
    '/api/settings': settings,
  }
  vi.stubGlobal('fetch', (address: string, init: RequestInit) => {
    const path = address.split('?')[0]
    if (init.method === 'GET') return Promise.resolve(Response.json(lists[path] ?? []))
    saved.push({ path, body: JSON.parse(String(init.body)) as unknown })
    return Promise.resolve(answer())
  })
  return saved
}

const open = (path: string) => {
  window.history.replaceState(null, '', path)
  render(<App />)
}
const refuse = (code: string, field: string) => () => Response.json({ code, field }, { status: 409 })

describe('categories and settings', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('shows that an item is off when its group is off', async () => {
    stubApi(() => Response.json(group))
    open('/categories')
    expect(within(await screen.findByRole('row', { name: /Diesel/ })).getByText('Group is inactive')).toBeInTheDocument()
    expect(within(screen.getByRole('row', { name: /Main group/ })).getByText('Active')).toBeInTheDocument()
  })

  it('asks about fines only for a main group, and shows a refusal at the field', async () => {
    const saved = stubApi(refuse('only_two_levels', 'parentId'))
    open('/categories')
    await clickButton(/Add category/)
    await userEvent.type(await screen.findByLabelText('Name in English'), 'Oil')
    await userEvent.type(screen.getByLabelText('Name in Arabic'), 'زيت')
    expect(screen.getByLabelText('Traffic fines')).toBeInTheDocument()
    expect(screen.getByLabelText('Price quote needed for an advance')).not.toBeChecked()
    await userEvent.click(screen.getByLabelText('Price quote needed for an advance'))

    await userEvent.click(screen.getByLabelText('Belongs to'))
    await userEvent.click(await screen.findByTitle('Fuel'))
    await waitFor(() => expect(screen.queryByLabelText('Traffic fines')).not.toBeInTheDocument())
    await clickButton(/Save/)

    expect(await screen.findByText(/or it belongs to a main group/)).toBeInTheDocument()
    expect(saved[0].body).toMatchObject({ nameEn: 'Oil', parentId: 1, vatApplicableByDefault: true, advanceNeedsQuotation: true })
  })

  it('shows what is not set yet, and saves numbers and switches as text', async () => {
    const saved = stubApi(() => Response.json(settings[0]))
    open('/settings')
    expect(await screen.findByText('15%')).toBeInTheDocument()
    const days = screen.getByRole('region', { name: 'Days to settle an advance' })
    expect(within(days).getByText('Not set yet')).toBeInTheDocument()

    await userEvent.click(within(days).getByRole('button', { name: /Edit/ }))
    await userEvent.type(await screen.findByRole('spinbutton'), '14')
    await clickButton(/Save/)
    await waitFor(() =>
      expect(saved).toEqual([{ path: '/api/settings/Advance.SettlementDays', body: { value: '14', rowVersion: 'AAM=' } }]))
    await waitFor(() => expect(screen.queryByRole('spinbutton')).not.toBeInTheDocument())

    const payer = screen.getByRole('region', { name: 'Approving and paying by different people' })
    await userEvent.click(within(payer).getByRole('button', { name: /Edit/ }))
    await userEvent.click(await screen.findByRole('switch'))
    await clickButton(/Save/)
    await waitFor(() => expect(saved[1].body).toEqual({ value: 'false', rowVersion: 'AAM=' }))
  })

  it.each(['150', '15.555', '-1'])('refuses the VAT rate %s and does not change it to another number', async (typed) => {
    const saved = stubApi(() => Response.json(settings[0]))
    open('/settings')
    await userEvent.click(within(await screen.findByRole('region', { name: 'VAT rate (%)' })).getByRole('button', { name: /Edit/ }))
    const box = await screen.findByRole('spinbutton')
    await userEvent.clear(box)
    await userEvent.type(box, typed)
    await clickButton(/Save/)
    expect(await screen.findByText('Write a number from 0 to 100, with at most 2 digits after the point')).toBeInTheDocument()
    expect(box).toHaveValue(typed)
    expect(saved).toEqual([])
  })

  it('does not save an empty VAT rate', async () => {
    const saved = stubApi(() => Response.json(settings[0]))
    open('/settings')
    await userEvent.click(within(await screen.findByRole('region', { name: 'VAT rate (%)' })).getByRole('button', { name: /Edit/ }))
    await userEvent.clear(await screen.findByRole('spinbutton'))
    await clickButton(/Save/)
    expect(await screen.findByText('Please fill this in')).toBeInTheDocument()
    expect(saved).toEqual([])
  })
})
