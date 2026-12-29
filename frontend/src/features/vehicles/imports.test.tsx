import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import i18n from '../../i18n'
import { clickButton } from '../../test/clickButton'

const all = ['vehicle.view', 'vehicle.manage', 'vehicle.assign', 'vehicle.documents.manage', 'admin.masters.manage']
const people = {
  saved: false, added: 137, changed: 2, unchanged: 0, issues: [], newCompanies: ['North Co'], newBranches: ['Riyadh', 'Tabuk'],
  newDepartments: [],
}
const lookup = { id: 5, nameEn: 'North Co', nameAr: 'شركة الشمال' }
const tamm = { company: lookup, recognised: true, saved: false, added: 45, changed: 0, unchanged: 0, issues: [], expected: 48, rows: 45, documents: 80, missing: ['ABC 1234'] }
const sara = { id: 7, name: 'Sara Test', employeeNo: 'EMP-0007' }
const omar = { id: 8, name: 'Omar Test', employeeNo: 'EMP-0008' }
const car = {
  id: 3, plateNumber: 'ABC 1234', brand: 'Toyota', model: 'Yaris', year: 2023, company: lookup, branch: null,
  driver: null, driverLeft: false, suggested: sara,
}
const employee = {
  id: 7, rowVersion: 'AA==', employeeNo: 'EMP-0007', name: 'Sara Test', nameAr: null, nationalId: '2000000007', company: lookup,
  branch: { id: 1, name: 'Riyadh' }, department: { id: 1, name: 'Sales' }, jobTitle: 'Driver', mobile: '0500000007', email: null,
  employmentStatus: 'Active', reportingManager: null, whatsAppOptIn: false,
}

/** Answers each upload with the next result, and remembers what was sent. */
function stubApi(permissions: string[], ...results: object[]) {
  const uploads: string[] = []
  const saved: { address: string; body: unknown }[] = []
  vi.stubGlobal('fetch', (address: string, init: RequestInit) => {
    if (init.method === 'POST') {
      uploads.push(address)
      return Promise.resolve(Response.json(results[uploads.length - 1]))
    }
    if (init.method === 'PUT') {
      saved.push({ address, body: JSON.parse(init.body as string) })
      return Promise.resolve(address.startsWith('/api/employees') ? Response.json(employee) : new Response(null, { status: 204 }))
    }
    if (address === '/api/auth/session') {
      return Promise.resolve(Response.json({
        email: 'a@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false, permissions,
      }))
    }
    const page = (items: object[]) => Response.json({ items, total: items.length })
    if (address.startsWith('/api/vehicles/drivers')) return Promise.resolve(page(saved.length > 0 ? [] : [car]))
    if (address.startsWith('/api/employees')) return Promise.resolve(page([employee]))
    if (address.startsWith('/api/vehicles')) return Promise.resolve(page([]))
    if (address.startsWith('/api/pick-lists/companies') || address.startsWith('/api/pick-lists/vehicle-types')) {
      return Promise.resolve(Response.json([lookup]))
    }
    if (address.startsWith('/api/pick-lists/employees')) return Promise.resolve(Response.json([sara, omar].map(({ id, name, employeeNo }) => ({ id, name: `${name} (${employeeNo})` }))))
    return Promise.resolve(Response.json([{ id: 1, name: 'First' }]))
  })
  return { uploads, saved }
}

const open = (path: string) => {
  window.history.replaceState(null, '', path)
  render(<App />)
}
const upload = async (label: string) =>
  userEvent.upload(await screen.findByLabelText(label, { selector: 'input' }), new File(['x'], 'list.xlsx'))
const pick = async (label: string | RegExp, option: string) => {
  await userEvent.click(await screen.findByLabelText(label, { selector: 'input' }))
  const options = await screen.findAllByText(option, { selector: '.ant-select-item-option-content' })
  await userEvent.click(options[options.length - 1])
}

describe('loading lists from Excel', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('names the mistakes in the employee list, then saves the corrected one', async () => {
    const api = stubApi(all, { ...people, issues: [{ row: 83, column: 'Iqama No', problem: 'WrongValue' }] }, people, { ...people, saved: true })
    open('/employees')
    await clickButton(/load employee list/i)
    await upload('Choose the Excel file')
    expect(await screen.findByRole('row', { name: '83 Iqama No This value is not allowed' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^save save$|^save$/i })).not.toBeInTheDocument()

    await upload('Choose the file again')
    expect(await screen.findByText('137')).toBeInTheDocument()
    expect(screen.getByText('Riyadh, Tabuk')).toBeInTheDocument()
    expect(screen.queryByText('New departments')).not.toBeInTheDocument()
    await clickButton(/save$/i)
    expect(await screen.findByText('The file is saved')).toBeInTheDocument()
    expect(api.uploads).toEqual([false, false, true].map((save) => `/api/employees/import?save=${save}`))
  })

  it('knows the company of the file, warns about missing rows, and asks only for the types', async () => {
    const api = stubApi(all, tamm, { ...tamm, saved: true })
    open('/vehicles')
    await clickButton(/load tamm file/i)
    await upload('Choose the Excel file')
    expect(await screen.findByText('The file says 48 vehicles, but has 45')).toBeInTheDocument()
    expect(screen.getByText('ABC 1234')).toBeInTheDocument()
    expect(screen.getByText('North Co')).toBeInTheDocument()
    expect(screen.queryByLabelText(/company|branch|department/i, { selector: 'input' })).not.toBeInTheDocument()

    const save = screen.getByRole('button', { name: /save$/i })
    expect(save).toBeDisabled()
    await pick('Type for private cars', 'North Co')
    await pick('Type for transport vehicles', 'North Co')
    await waitFor(() => expect(save).toBeEnabled())
    await userEvent.click(save)
    expect(await screen.findByText('The file is saved')).toBeInTheDocument()
    expect(api.uploads).toEqual([
      '/api/vehicles/import?save=false',
      '/api/vehicles/import?carTypeId=5&otherTypeId=5&save=true',
    ])
  })

  it('asks once for the company of a file it does not know, and checks the file again with it', async () => {
    const unknown = { ...tamm, company: null, recognised: false, added: 0, changed: 3, missing: [] }
    const chosen = { ...unknown, company: lookup, missing: ['XYZ 9'] }
    const api = stubApi(all, unknown, chosen, { ...chosen, saved: true })
    open('/vehicles')
    await clickButton(/load tamm file/i)
    await upload('Choose the Excel file')
    await waitFor(() => expect(screen.getByRole('button', { name: /save$/i })).toBeDisabled())
    await pick('Company of this file', 'North Co')
    expect(await screen.findByText('XYZ 9')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('button', { name: /save$/i })).toBeEnabled())
    await clickButton(/save$/i)
    expect(await screen.findByText('The file is saved')).toBeInTheDocument()
    expect(api.uploads).toEqual([
      '/api/vehicles/import?save=false', '/api/vehicles/import?companyId=5&save=false', '/api/vehicles/import?companyId=5&save=true',
    ])
  })

  it('is only for someone who may do everything the file does', async () => {
    stubApi(['admin.masters.manage'])
    open('/employees')
    expect(await screen.findByRole('button', { name: /add employee/i })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /load employee list/i })).not.toBeInTheDocument()
  })

  it('keeps the company of an employee when the user may not choose it, and never changes the number', async () => {
    const api = stubApi(['admin.masters.manage'])
    open('/employees')
    await clickButton(/^edit edit$|edit$/i)
    expect(screen.getByText('This number never changes')).toBeInTheDocument()
    expect(screen.queryByLabelText('Employee number', { selector: 'input' })).not.toBeInTheDocument()
    await clickButton(/save$/i)
    await waitFor(() => expect(api.saved).toHaveLength(1))
    expect(api.saved[0].body).toMatchObject({ companyId: 5, nationalId: '2000000007' })
  })

  it('has every text in Arabic', () => {
    const keys = (value: object): string[] => Object.entries(value).flatMap(([key, inner]) =>
      (typeof inner === 'object' && inner !== null ? keys(inner as object).map((k) => `${key}.${k}`) : [key]))
    const texts = (locale: string) => keys(i18n.getResourceBundle(locale, 'translation') as object)
    expect(texts('ar')).toEqual(texts('en'))
  })
})

describe('vehicle drivers', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('confirms the driver of the Tamm file', async () => {
    const api = stubApi(all)
    open('/vehicle-drivers')
    expect(await screen.findByText('Vehicles that need a driver: 1')).toBeInTheDocument()
    await clickButton(/use this driver/i)
    expect(within(await screen.findByRole('dialog')).getByText('Sara Test (EMP-0007)')).toBeInTheDocument()
    await clickButton(/save$/i)
    expect(await screen.findByText('Every vehicle has a driver')).toBeInTheDocument()
    expect(api.saved).toEqual([{ address: '/api/vehicles/3/driver', body: { employeeId: 7 } }])
  })

  it('asks only for the driver, because the branch follows', async () => {
    const api = stubApi(all)
    open('/vehicle-drivers')
    await clickButton(/choose driver/i)
    await pick('Main driver', 'Omar Test (EMP-0008)')
    expect(screen.getByText('The vehicle goes to the branch and department of this employee.')).toBeInTheDocument()
    await clickButton(/save$/i)
    await waitFor(() => expect(api.saved).toHaveLength(1))
    expect(api.saved[0].body).toEqual({ employeeId: 8 })
  })
})
