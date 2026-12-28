import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import i18n from '../../i18n'
import { clickButton } from '../../test/clickButton'

const all = ['vehicle.view', 'vehicle.manage', 'vehicle.assign', 'vehicle.documents.manage', 'admin.masters.manage']
const good = {
  saved: false, vehicles: 77, drivers: 70, documents: 140, newEmployees: 65, knownEmployees: 2, newCompanies: ['North Co'],
  newVehicleTypes: [], newBranches: ['Riyadh', 'Tabuk'], newDepartments: [], issues: [],
}
const bad = {
  ...good,
  issues: [
    { sheet: 'Vehicles', row: 7, column: 'Year', problem: 'WrongValue' },
    { sheet: 'Employees', row: 3, column: 'Mobile', problem: 'Required' },
  ],
}

/** Answers each upload with the next result, and remembers the addresses. */
function stubApi(permissions: string[], ...results: object[]) {
  const uploads: string[] = []
  let lists = 0
  vi.stubGlobal('fetch', (address: string, init: RequestInit) => {
    if (init.method === 'POST') {
      uploads.push(address)
      return Promise.resolve(Response.json(results[uploads.length - 1]))
    }
    if (address === '/api/auth/session') {
      return Promise.resolve(Response.json({
        email: 'a@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false, permissions,
      }))
    }
    if (address.startsWith('/api/vehicles?')) lists++
    return Promise.resolve(Response.json(address.startsWith('/api/vehicles?') ? { items: [], total: 0 } : []))
  })
  return { uploads, lists: () => lists }
}

const open = () => {
  window.history.replaceState(null, '', '/vehicles')
  render(<App />)
}
const choose = async (label: string) =>
  userEvent.upload(await screen.findByLabelText(label, { selector: 'input' }), new File(['x'], 'vehicles.xlsx'))

describe('import of vehicles', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('is only for someone who may do everything the file does', async () => {
    stubApi(all.filter((permission) => permission !== 'admin.masters.manage'))
    open()
    expect(await screen.findByRole('button', { name: /add vehicle/i })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /import from excel/i })).not.toBeInTheDocument()
  })

  it('names the mistakes and saves nothing, then imports the corrected file', async () => {
    const api = stubApi(all, bad, good, { ...good, saved: true })
    open()
    await clickButton(/import from excel/i)
    expect(screen.getByRole('link', { name: /download the template/i })).toHaveAttribute('href', '/templates/vehicle-import.xlsx')

    await choose('Choose the filled-in file')
    expect(await screen.findByText('Mistakes in the file: 2')).toBeInTheDocument()
    expect(screen.getByRole('row', { name: 'Vehicles 7 Year This value is not allowed' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^save import$/i })).not.toBeInTheDocument()

    await choose('Choose the file again')
    expect(await screen.findByText('Riyadh, Tabuk')).toBeInTheDocument()
    expect(screen.getByText('77')).toBeInTheDocument()
    expect(screen.queryByText('New departments')).not.toBeInTheDocument()
    expect(api.uploads).toEqual(['/api/vehicles/import?save=false', '/api/vehicles/import?save=false'])

    const before = api.lists()
    await clickButton(/^save import$/i)
    expect(await screen.findByText('The import is saved')).toBeInTheDocument()
    expect(api.uploads[2]).toBe('/api/vehicles/import?save=true')
    await waitFor(() => expect(api.lists()).toBeGreaterThan(before))
  })

  it('has every text in Arabic', () => {
    const keys = (locale: string) => Object.keys((i18n.getResourceBundle(locale, 'translation') as { vehicleImport: { problem: object } }).vehicleImport.problem)
    expect(keys('ar')).toEqual(keys('en'))
  })
})
