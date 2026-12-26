import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { companyToday } from '../../components/dates'
import i18n from '../../i18n'
import { clickButton } from '../../test/clickButton'
import { groupNames, permissionGroups, toKey } from './permissions'

const role = {
  id: 5, rowVersion: 'AAE=', name: 'Accountant', description: null, isActive: true,
  permissions: ['finance.verify', 'something.new'],
}
const user = {
  id: 9, rowVersion: 'AAE=', email: 'omar@example.test', employee: null, roles: ['Accountant'],
  mustChangePassword: false, isLocked: false, passwordWaiting: false, isActive: true,
}
const grant = {
  id: 2, rowVersion: 'AAI=', role: { id: 5, name: 'Accountant' }, scopeType: 'Branch',
  branch: { id: 1, name: 'Riyadh' }, department: null, validFrom: '2026-01-31', validTo: null, endedAt: null, status: 'Active',
  confirmation: null,
}
const waiting = {
  id: 7, rowVersion: 'AAM=', kind: 'Role', user: 'Omar Ali', role: 'Finance Manager', scopeType: 'Branch', area: 'Riyadh',
  validFrom: '2026-01-31', validTo: null, askedBy: 'Sara Saleh', askedAt: '2026-01-30T10:00:00Z', isMine: false, mayConfirm: true,
}
const session = { email: 'a@example.test', name: null, roles: [], idleMinutes: 30, mustChangePassword: false, get language() { return i18n.language } }
const permissions = ['admin.users.manage', 'admin.roles.manage']

/** Answers by address, and remembers what was saved. */
function stubApi(save: (path: string) => Response, start: object = { ...session, permissions }, waits: object[] = []) {
  const saved: { path: string; method: string; body: unknown }[] = []
  vi.stubGlobal('fetch', (path: string, init: RequestInit) => {
    if (init.method !== 'GET') {
      saved.push({ path, method: init.method ?? '', body: JSON.parse(String(init.body)) as unknown })
      return Promise.resolve(save(path))
    }
    if (path.startsWith('/api/auth/session')) return Promise.resolve(Response.json(start))
    if (path === '/api/access-confirmations') return Promise.resolve(Response.json(waits))
    if (path.startsWith('/api/pick-lists/roles')) return Promise.resolve(Response.json([{ id: 5, name: 'Accountant' }]))
    if (path.startsWith('/api/pick-lists')) return Promise.resolve(Response.json([]))
    if (path.endsWith('/roles')) return Promise.resolve(Response.json([grant, { ...grant, id: 1, endedAt: '2026-02-01T21:30:00Z', status: 'Ended' }]))
    if (path.endsWith('/backups')) return Promise.resolve(Response.json([]))
    return Promise.resolve(Response.json({ items: [path.startsWith('/api/roles') ? role : user], total: 1 }))
  })
  return saved
}

const open = (path: string) => {
  window.history.replaceState(null, '', path)
  render(<App />)
}

describe('users and roles', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('knows all 31 permissions, each once', () => {
    const keys = groupNames.flatMap((group) => permissionGroups[group].map(toKey))
    expect(new Set(keys).size).toBe(31)
    expect(keys).toHaveLength(31)
  })

  it('changes the permissions of a role and keeps one it does not know', async () => {
    const saved = stubApi(() => Response.json(role))
    open('/roles')
    await clickButton(/edit/i)
    expect(await screen.findByLabelText('Check approved requests')).toBeChecked()
    await userEvent.click(screen.getByLabelText('Check approved requests'))
    await userEvent.click(screen.getByLabelText('Record payments'))
    await clickButton(/save/i)

    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({
      path: '/api/roles/5', method: 'PUT',
      body: { permissions: ['something.new', 'finance.payment.record'], rowVersion: 'AAE=' },
    })
  })

  it('asks for a temporary password for a new user, but not when editing', async () => {
    const saved = stubApi(() => Response.json(user))
    open('/users')
    await clickButton(/edit/i)
    expect(await screen.findByLabelText('New temporary password')).toHaveValue('')
    await clickButton(/save/i)
    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({ path: '/api/users/9', body: { email: 'omar@example.test', isActive: true } })

    await clickButton(/add user/i)
    await userEvent.type(await screen.findByLabelText('Email'), 'new@example.test')
    await clickButton(/save/i)
    expect(await screen.findByText('Please fill this in')).toBeInTheDocument()
    expect(saved).toHaveLength(1)
  })

  it('tells an admin that another one must give them a role', async () => {
    stubApi(() => Response.json(grant), { ...session, email: user.email, permissions })
    open('/users')
    await clickButton(/access/i)
    expect(await screen.findByText(/Another administrator must do it/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /give a role/i })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: /end now/i })).toBeInTheDocument()
  })

  it('does not let an admin choose the employee of their own sign-in', async () => {
    stubApi(() => Response.json(user), { ...session, email: user.email, permissions })
    open('/users')
    await clickButton(/edit/i)
    expect(await screen.findByLabelText('Employee')).toBeDisabled()
    expect(screen.getByText(/Another administrator must do it/)).toBeInTheDocument()
  })

  it('gives a role from today, and ends one after a question', async () => {
    const saved = stubApi((path) =>
      path.endsWith('/end') ? Response.json({ code: 'last_admin' }, { status: 409 }) : Response.json(grant),
    )
    open('/users')
    await clickButton(/access/i)
    const list = within((await screen.findByRole('heading', { name: 'Roles' })).closest('section')!)
    expect(await list.findAllByText('31/01/2026')).toHaveLength(2)
    expect(list.getByText('02/02/2026')).toBeInTheDocument() // In Riyadh the next day has started.
    expect(list.getAllByRole('button', { name: /end now/i })).toHaveLength(1) // Not for the ended one.

    await userEvent.click(list.getByRole('button', { name: /end now/i }))
    expect(saved).toHaveLength(0)
    await userEvent.click(within(await screen.findByRole('tooltip')).getByRole('button', { name: /end now/i }))
    expect(await screen.findByText(/First give another user full administrator access/)).toBeInTheDocument()
    expect(saved[0]).toMatchObject({ path: '/api/users/9/roles/2/end', body: { endNow: true, rowVersion: 'AAI=' } })

    await userEvent.click(list.getByRole('button', { name: /give a role/i }))
    await userEvent.click(await screen.findByLabelText('Role'))
    await userEvent.click(await screen.findByTitle('Accountant'))
    await clickButton(/save/i)
    await waitFor(() => expect(saved).toHaveLength(2))
    expect(saved[1]).toMatchObject({
      path: '/api/users/9/roles', method: 'POST',
      body: { roleId: 5, scopeType: 'All', validFrom: companyToday(), validTo: null },
    })
  })

  it('has short day names in the Arabic calendar, so they fit', async () => {
    await i18n.changeLanguage('ar')
    stubApi(() => Response.json(grant))
    open('/users')
    await clickButton(/الصلاحيات/)
    await clickButton(/منح دور/)
    await userEvent.click(await screen.findByLabelText('آخر يوم'))
    const days = await screen.findAllByText(/^[حنثرخجس]$/)
    expect(days.map((day) => day.textContent)).toEqual(['س', 'ح', 'ن', 'ث', 'ر', 'خ', 'ج'])
  })

  it('makes the user choose an own password before anything else', async () => {
    let refuse = true
    const saved = stubApi(
      () =>
        refuse
          ? Response.json({ code: 'weak_password', field: 'newPassword' }, { status: 409 })
          : Response.json({ ...session, permissions }),
      { ...session, mustChangePassword: true, permissions: [] },
    )
    open('/users')
    await userEvent.type(await screen.findByLabelText('Temporary password'), 'temp-pass1')
    expect(screen.queryByRole('button', { name: 'Menu' })).not.toBeInTheDocument()
    await userEvent.type(screen.getByLabelText('New password'), 'my-own-pass2')
    await userEvent.type(screen.getByLabelText('New password again'), 'something-else')
    await clickButton(/save and continue/i)
    expect(await screen.findByText('The two new passwords are not the same')).toBeInTheDocument()
    expect(saved).toHaveLength(0)

    await userEvent.clear(screen.getByLabelText('New password again'))
    await userEvent.type(screen.getByLabelText('New password again'), 'my-own-pass2')
    await clickButton(/save and continue/i)
    expect(await screen.findByText('Use at least 8 characters, with letters and numbers.')).toBeInTheDocument()

    refuse = false
    await clickButton(/save and continue/i)
    expect(await screen.findByText('omar@example.test')).toBeInTheDocument()
    expect(saved[1]).toMatchObject({
      path: '/api/auth/password', body: { currentPassword: 'temp-pass1', newPassword: 'my-own-pass2' },
    })
  })

  it('confirms what waits for a second administrator, after a question', async () => {
    const saved = stubApi(() => new Response(null, { status: 204 }), undefined, [waiting])
    open('/users')

    expect(await screen.findByText('Omar Ali')).toBeInTheDocument()
    expect(screen.getByText('Finance Manager')).toBeInTheDocument()
    expect(screen.getByText('Sara Saleh')).toBeInTheDocument()
    await clickButton(/Confirm$/)
    expect(saved).toEqual([])
    const question = (await screen.findByText('Confirm this?')).closest<HTMLElement>('.ant-popover')!
    await userEvent.click(within(question).getByRole('button', { name: 'Confirm' }))

    await waitFor(() => expect(saved).toEqual([
      { path: '/api/access-confirmations/Role/7', method: 'POST', body: { confirm: true, rowVersion: 'AAM=' } },
    ]))
  })

  it('lets the administrator who asked only take it back', async () => {
    stubApi(() => new Response(null, { status: 204 }), undefined, [
      { ...waiting, isMine: true, mayConfirm: false },
      { ...waiting, id: 8, kind: 'Password', user: 'Huda', role: null, scopeType: null, area: null, validFrom: null, mayConfirm: false },
    ])
    open('/users')

    expect(await screen.findByText('You asked for this. Another administrator has to confirm it.')).toBeInTheDocument()
    expect(screen.getByText('This is for you. Another administrator has to confirm it.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Take back$/ })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Confirm$|Refuse$/ })).not.toBeInTheDocument()
  })

  it('shows on the home page how much waits', async () => {
    stubApi(() => Response.json({}), undefined, [waiting, { ...waiting, id: 8 }])
    open('/')

    expect(await screen.findByText('2 waiting')).toBeInTheDocument()
  })
})
