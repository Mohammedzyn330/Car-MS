import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import i18n from '../../i18n'
import { clickButton } from '../../test/clickButton'

const rule = {
  priority: 100, minAmount: null, maxAmount: null, branchId: null, departmentId: null, categoryId: null,
  requestType: null,
}
const step = { approverType: 'DepartmentManager', roleId: null, userId: null, scopeRule: 'Any', minAmount: null }
const standard = {
  id: 1, name: 'Standard approval', isActive: true, version: 1, validFrom: '2026-01-01', rowVersion: 'AAE=',
  rules: [rule], steps: [step, { ...step, approverType: 'Role', roleId: 6, minAmount: 500 }],
}

function stubApi() {
  const saved: { path: string; method: string; body: unknown }[] = []
  const lists: Record<string, unknown> = {
    '/api/auth/session': {
      email: 'a@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false,
      permissions: ['admin.workflows.manage'],
    },
    '/api/approval-workflows': [standard],
    '/api/approval-workflows/choices': {
      roles: [
        { id: 6, name: 'Finance Manager', canApprove: true }, { id: 3, name: 'Accountant', canApprove: false },
      ],
      users: [
        { id: 1, name: 'Omar Ali · x1@example.test', canApprove: true },
        { id: 2, name: 'Sara Test · x2@example.test', canApprove: true },
        { id: 7, name: 'Sara Clerk · x7@example.test', canApprove: false },
      ],
      branches: [], departments: [], categories: [],
    },
  }
  vi.stubGlobal('fetch', (address: string, init: RequestInit) => {
    const path = address.split('?')[0]
    if (init.method === 'GET') return Promise.resolve(Response.json(lists[path] ?? []))
    saved.push({ path, method: init.method ?? '', body: JSON.parse(String(init.body)) as unknown })
    return Promise.resolve(Response.json(standard))
  })
  return saved
}

const open = () => {
  window.history.replaceState(null, '', '/approval-routes')
  render(<App />)
}

describe('approval routes', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('shows who approves, and from which amount, in words', async () => {
    stubApi()
    open()

    expect(await screen.findByText('Department manager')).toBeInTheDocument()
    expect(screen.getByText('Finance Manager')).toBeInTheDocument()
    expect(screen.getByText(/only above SAR 500\.00/)).toBeInTheDocument()
    expect(screen.getByText('All requests')).toBeInTheDocument()
  })

  it('finds a person by name, and offers only people and roles that may approve', async () => {
    const saved = stubApi()
    open()
    await clickButton(/New route/)
    await userEvent.type(await screen.findByLabelText('Name'), 'Night shift')
    await userEvent.click(screen.getByLabelText('Role'))
    expect(await screen.findByTitle('Finance Manager')).toBeInTheDocument()
    expect(screen.queryByTitle('Accountant')).not.toBeInTheDocument()

    await userEvent.click(screen.getByLabelText('Approver'))
    await userEvent.click(await screen.findByTitle('One person'))
    await userEvent.type(await screen.findByLabelText('Person'), 'sara')
    expect(await screen.findByTitle(/Sara Test/)).toBeInTheDocument()
    expect(screen.queryByTitle(/Omar|Clerk/)).not.toBeInTheDocument()
    await userEvent.click(screen.getByTitle(/Sara Test/))
    await clickButton(/Save/)

    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({ method: 'POST', body: { steps: [{ approverType: 'SpecificUser', userId: 2 }] } })
  })

  it('saves a change of an existing route with its version', async () => {
    const saved = stubApi()
    open()
    await clickButton(/Edit/)
    const drawer = await screen.findByRole('dialog')
    expect(within(drawer).getByText(/a new version/)).toBeInTheDocument()

    await clickButton(/Save/)

    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({
      path: '/api/approval-workflows/1', method: 'PUT',
      body: { name: 'Standard approval', rowVersion: 'AAE=', rules: [{ priority: 100 }], steps: [{}, { minAmount: 500 }] },
    })
  })
})
