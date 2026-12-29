import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { companyToday } from '../../components/dates'
import i18n from '../../i18n'
import { clickButton } from '../../test/clickButton'

const vehicle = {
  id: 4, rowVersion: 'AAE=', vehicleNo: 'VEH-000004', plateNumber: '1234 ABC', brand: 'Toyota', model: 'Hilux', year: 2024,
  color: null, vin: null, sequenceNumber: null, vehicleType: { id: 1, nameEn: 'Truck', nameAr: 'شاحنة' }, company: { id: 5, nameEn: 'North Co', nameAr: 'شركة الشمال' }, branch: { id: 1, name: 'Riyadh' },
  department: { id: 2, name: 'Transport' }, ownership: 'Company', status: 'Active', latestOdometer: null,
  latestOdometerDate: null, hasExpiredDocument: true, photoFileId: null,
}
const assignment = {
  id: 7, rowVersion: 'AAI=', employee: { id: 3, name: 'Omar' },
  assignmentType: { id: 1, nameEn: 'Permanent', nameAr: 'دائم', requiresLastDay: false },
  isPrimary: true, otherBranch: true, remarks: 'Helps out', validFrom: '2026-01-31', validTo: null, endedAt: null, status: 'Active',
}
const document = {
  id: 8, rowVersion: 'AAM=', type: 'Insurance', name: null, provider: 'Test Insurer', reference: 'POL-1', issueDate: null,
  expiryDate: '2026-02-28', responsibleEmployee: null, status: 'Expired', fileName: null,
}
const all = ['vehicle.view', 'vehicle.manage', 'vehicle.assign', 'vehicle.documents.manage']

/** Answers by address, and remembers what was saved. */
function stubApi(permissions: string[], answer: () => Response = () => Response.json(vehicle), listed: object = vehicle) {
  const saved: { path: string; method: string; body: unknown }[] = []
  const lists: Record<string, unknown> = {
    '/api/auth/session': { email: 'a@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false, permissions },
    '/api/vehicles/4/assignments': [
      assignment,
      {
        ...assignment, id: 9, employee: { id: 6, name: 'Huda' }, validTo: '2026-03-31', otherBranch: false,
        assignmentType: { id: 2, nameEn: 'Temporary', nameAr: 'مؤقت', requiresLastDay: true },
      },
    ],
    '/api/vehicles/4/documents': [document, { ...document, id: 6, status: 'Replaced', expiryDate: '2025-02-28' }],
    '/api/pick-lists/employees': [{ id: 3, name: 'Omar', branchId: 1 }, { id: 5, name: 'Sara', branchId: 9 }],
    '/api/pick-lists/vehicle-assignment-types': [
      { id: 1, nameEn: 'Permanent', nameAr: 'دائم', requiresLastDay: false },
      { id: 2, nameEn: 'Temporary', nameAr: 'مؤقت', requiresLastDay: true },
    ],
    '/api/vehicles': { items: [listed], total: 1 },
  }
  vi.stubGlobal('fetch', (address: string, init: RequestInit) => {
    const path = address.split('?')[0]
    if (init.method !== 'GET') {
      const body = init.body instanceof FormData ? init.body : (JSON.parse(String(init.body)) as unknown)
      saved.push({ path, method: init.method ?? '', body })
      return Promise.resolve(answer())
    }
    return Promise.resolve(Response.json(lists[path] ?? []))
  })
  return saved
}

const open = () => {
  window.history.replaceState(null, '', '/vehicles')
  render(<App />)
}

describe('vehicles', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('shows an employee the vehicle and its documents, but nothing to change', async () => {
    stubApi(['vehicle.view'])
    open()
    expect(await screen.findByText('1234 ABC')).toBeInTheDocument()
    expect(screen.getAllByText('Document expired').length).toBeGreaterThan(0)
    expect(screen.queryByRole('button', { name: /add vehicle|edit|drivers/i })).not.toBeInTheDocument()

    await clickButton(/documents/i)
    expect(await screen.findByText('28/02/2026')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /renew|correct|add document/i })).not.toBeInTheDocument()
  })

  it('asks for the day of an odometer reading only when there is one', async () => {
    const saved = stubApi(all)
    open()
    await clickButton(/edit/i)
    expect(await screen.findByLabelText('Plate number')).toHaveValue('1234 ABC')
    expect(screen.queryByLabelText('Day of the reading')).not.toBeInTheDocument()
    await userEvent.type(screen.getByLabelText('Odometer (km)'), '45000')
    expect(await screen.findByLabelText('Day of the reading')).toBeInTheDocument()
    await clickButton(/save/i)
    expect(await screen.findByText('Please fill this in')).toBeInTheDocument()
    expect(saved).toHaveLength(0)

    await userEvent.clear(screen.getByLabelText('Odometer (km)'))
    await clickButton(/save/i)
    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({
      path: '/api/vehicles/4', method: 'PUT',
      body: { vehicleTypeId: 1, companyId: 5, branchId: 1, departmentId: 2, latestOdometer: null, rowVersion: 'AAE=' },
    })
  })

  it('warns about an employee of another branch and needs a reason', async () => {
    const saved = stubApi(all, () => Response.json(assignment))
    open()
    await clickButton(/drivers/i)
    expect(await screen.findByText('Other branch')).toBeInTheDocument()
    await clickButton(/add driver/i)
    await userEvent.click(await screen.findByLabelText('Type of assignment'))
    await userEvent.click(await screen.findByTitle('Permanent'))
    await userEvent.click(screen.getByLabelText('Employee'))
    await userEvent.click(await screen.findByTitle('Omar'))
    expect(screen.queryByText('This employee works in another branch')).not.toBeInTheDocument()
    await userEvent.click(screen.getByLabelText('Employee'))
    await userEvent.click(await screen.findByTitle('Sara'))
    expect(await screen.findByText('This employee works in another branch')).toBeInTheDocument()

    await clickButton(/save/i)
    expect((await screen.findAllByText('Please fill this in')).length).toBeGreaterThan(0)
    expect(saved).toHaveLength(0)
    await userEvent.type(screen.getByLabelText('Remarks'), 'Helps for a week')
    await clickButton(/save/i)
    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toMatchObject({
      path: '/api/vehicles/4/assignments', method: 'POST',
      body: { employeeId: 5, assignmentTypeId: 1, validFrom: companyToday(), remarks: 'Helps for a week', isPrimary: false },
    })
  })

  it('asks for the last day only when the type needs one, and forgets an old refusal', async () => {
    const saved = stubApi(all, () => Response.json({ code: 'already_has_main_user', field: 'isPrimary' }, { status: 409 }))
    open()
    await clickButton(/drivers/i)
    await clickButton(/add driver/i)
    expect(await screen.findByText('Leave empty if there is no end')).toBeInTheDocument()
    await userEvent.click(screen.getByLabelText('Employee'))
    await userEvent.click(await screen.findByTitle('Omar'))
    await userEvent.click(screen.getByLabelText('Type of assignment'))
    await userEvent.click(await screen.findByTitle('Temporary'))
    await waitFor(() => expect(screen.queryByText('Leave empty if there is no end')).not.toBeInTheDocument())
    await clickButton(/save/i)
    expect(await screen.findByText('Please fill this in')).toBeInTheDocument()
    expect(saved).toHaveLength(0)

    await userEvent.click(screen.getByLabelText('Type of assignment'))
    await userEvent.click(await screen.findByTitle('Permanent'))
    await userEvent.click(screen.getByLabelText('Main driver'))
    await clickButton(/save/i)
    expect(await screen.findByText(/Another employee is the main driver/)).toBeInTheDocument()
    await userEvent.click(screen.getByLabelText('Main driver'))
    await waitFor(() => expect(screen.queryByText(/Another employee is the main driver/)).not.toBeInTheDocument())
  })

  it('asks for a new day when the odometer reading changes', async () => {
    const saved = stubApi(all, undefined, { ...vehicle, latestOdometer: 45000, latestOdometerDate: '2026-01-31' })
    open()
    await clickButton(/edit/i)
    expect(await screen.findByLabelText('Day of the reading')).toHaveValue('31/01/2026')
    await userEvent.type(screen.getByLabelText('Odometer (km)'), '1')
    await waitFor(() => expect(screen.getByLabelText('Day of the reading')).toHaveValue(''))
    await clickButton(/save/i)
    expect(await screen.findByText('Please fill this in')).toBeInTheDocument()
    expect(saved).toHaveLength(0)
  })

  it('does not let a temporary assignment lose its last day', async () => {
    const saved = stubApi(all)
    open()
    await clickButton(/drivers/i)
    await userEvent.click((await screen.findAllByRole('button', { name: /change last day/i }))[1])
    const last = await screen.findByLabelText('Last day')
    expect(screen.queryByText('Leave empty if there is no end')).not.toBeInTheDocument()
    // It takes clicks only while the mouse is over the field, which jsdom cannot tell.
    await userEvent.setup({ pointerEventsCheck: 0 }).click(last.closest('.ant-picker')!.querySelector('.ant-picker-clear')!)
    await clickButton(/save/i)
    expect(await screen.findByText('Please fill this in')).toBeInTheDocument()
    expect(saved).toHaveLength(0)
  })

  it('renews a document as a new one, and corrects the current one', async () => {
    const saved = stubApi(all, () => Response.json({ code: 'renewal_not_later', field: 'expiryDate' }, { status: 409 }))
    open()
    await clickButton(/documents/i)
    expect(await screen.findByText('Replaced')).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /correct/i })).toHaveLength(1) // Not for the replaced one.

    await clickButton(/renew/i)
    expect(await screen.findByLabelText('Issued by')).toHaveValue('Test Insurer')
    expect(screen.getByLabelText('Document number')).toHaveValue('')
    expect(screen.getByLabelText('Expiry day')).toHaveValue('')
    await clickButton(/cancel/i)

    await clickButton(/correct/i)
    expect(await screen.findByLabelText('Expiry day')).toHaveValue('28/02/2026')
    await clickButton(/save/i)
    expect(await screen.findByText(/must expire later than the current one/)).toBeInTheDocument()
    expect(saved[0]).toMatchObject({
      path: '/api/vehicles/4/documents/8', method: 'PUT', body: { type: 'Insurance', reference: 'POL-1', rowVersion: 'AAM=' },
    })
  })

  it('uploads a file for a document, and offers it for download afterwards', async () => {
    const saved = stubApi(all, () => new Response(null, { status: 204 }))
    open()
    fireEvent.click(await screen.findByRole('button', { name: /Documents/ }))
    const input = await screen.findByLabelText('Add file', { selector: 'input' })

    fireEvent.change(input, { target: { files: [new File(['%PDF-'], 'policy.pdf', { type: 'application/pdf' })] } })

    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0].path).toBe('/api/vehicles/4/documents/8/file')
    expect((saved[0].body as FormData).get('file')).toHaveProperty('name', 'policy.pdf')
    expect(await screen.findByText('The file is saved')).toBeInTheDocument()
  })
})
