import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import i18n from '../../i18n'

const branch = {
  id: 7, rowVersion: 'AAE=', code: 'RUH', name: 'Riyadh', address: null, phone: null, email: null,
  manager: null, isActive: true,
}
const vendor = {
  id: 3, rowVersion: 'AAE=', code: 'V1', name: 'Test Garage', type: 'Workshop', vatNumber: null,
  contactName: null, phone: null, email: null, isActive: true,
}

/** Answers by address, and remembers what was saved. */
function stubApi(permissions: string[], save: () => Response = () => Response.json(branch)) {
  const saved: { path: string; method: string; body: unknown }[] = []
  vi.stubGlobal('fetch', (path: string, init: RequestInit) => {
    if (init.method !== 'GET') {
      saved.push({ path, method: init.method ?? '', body: JSON.parse(String(init.body)) as unknown })
      return Promise.resolve(save())
    }
    if (path.startsWith('/api/auth/session')) {
      return Promise.resolve(Response.json({ email: 'a@example.test', idleMinutes: 30, mustChangePassword: false, permissions }))
    }
    if (path.startsWith('/api/pick-lists')) return Promise.resolve(Response.json([]))
    if (path.endsWith('/bank')) return Promise.resolve(new Response(null, { status: 204 }))
    const item = path.startsWith('/api/vendors') ? vendor : branch
    return Promise.resolve(Response.json({ items: [item], total: 1 }))
  })
  return saved
}

const menu = async () => within(await screen.findByRole('navigation', { name: 'Menu' }))

describe('organization pages', () => {
  beforeEach(async () => {
    window.history.replaceState(null, '', '/')
    await i18n.changeLanguage('en')
  })

  it('shows only the pages the user may open', async () => {
    stubApi(['vendor.bank.manage'])
    render(<App />)
    expect((await menu()).getByRole('link', { name: 'Vendors' })).toBeInTheDocument()
    expect((await menu()).queryByRole('link', { name: 'Branches' })).not.toBeInTheDocument()
  })

  it('does not open a page by its address without the permission', async () => {
    window.history.replaceState(null, '', '/branches')
    stubApi([])
    render(<App />)
    expect(await screen.findByText('Not found')).toBeInTheDocument()
  })

  it('adds a branch after asking for what is missing', async () => {
    const saved = stubApi(['admin.masters.manage'])
    render(<App />)
    await userEvent.click((await menu()).getByRole('link', { name: 'Branches' }))
    expect(await screen.findByText('Riyadh')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: /add branch/i }))
    await userEvent.type(await screen.findByLabelText('Code'), 'JED')
    await userEvent.click(screen.getByRole('button', { name: /save/i }))
    expect(await screen.findByText('Please fill this in')).toBeInTheDocument()
    expect(saved).toHaveLength(0)

    await userEvent.type(screen.getByLabelText('Name'), 'Jeddah')
    await userEvent.click(screen.getByRole('button', { name: /save/i }))
    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({
      path: '/api/branches', method: 'POST', body: { code: 'JED', name: 'Jeddah', email: null, isActive: true },
    })
    await waitFor(() => expect(screen.queryByLabelText('Code')).not.toBeInTheDocument())
  })

  it('sends the version with a change and shows a refusal at the right field', async () => {
    window.history.replaceState(null, '', '/branches')
    const saved = stubApi(['admin.masters.manage'], () =>
      Response.json({ code: 'duplicate', field: 'code' }, { status: 409 }),
    )
    render(<App />)
    await userEvent.click(await screen.findByRole('button', { name: /edit/i }))
    expect(await screen.findByLabelText('Code')).toHaveValue('RUH')
    await userEvent.click(screen.getByRole('button', { name: /save/i }))

    expect(await screen.findByText('This is already used. Write a different one.')).toBeInTheDocument()
    expect(saved[0]).toMatchObject({ path: '/api/branches/7', method: 'PUT', body: { rowVersion: 'AAE=' } })
    expect(screen.getByLabelText('Code')).toBeInTheDocument()
  })

  it('shows bank details only with that permission, and no edit button without the other one', async () => {
    window.history.replaceState(null, '', '/vendors')
    stubApi(['vendor.bank.manage'])
    const { unmount } = render(<App />)
    await userEvent.click(await screen.findByRole('button', { name: /bank details/i }))
    expect(await screen.findByLabelText('IBAN')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /edit|add vendor/i })).not.toBeInTheDocument()
    unmount()

    stubApi(['admin.masters.manage'])
    render(<App />)
    expect(await screen.findByRole('button', { name: /edit/i })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /bank details/i })).not.toBeInTheDocument()
  })

  it('goes to the login page when the session has ended', async () => {
    stubApi(['admin.masters.manage'])
    render(<App />)
    const link = (await menu()).getByRole('link', { name: 'Branches' })
    vi.stubGlobal('fetch', () => Promise.resolve(Response.json({ status: 401 }, { status: 401 })))
    await userEvent.click(link)
    expect(await screen.findByText('You were signed out. Please sign in again.')).toBeInTheDocument()
  })
})
