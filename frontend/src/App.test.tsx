import { act, fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import i18n from './i18n'

const MINUTE = 60_000
const fetchMock = vi.fn<typeof fetch>()

const session = (permissions: string[] = []) =>
  Response.json({ email: 'sara@example.test', name: null, roles: [], idleMinutes: 30, language: i18n.language, mustChangePassword: false, permissions })
const signedOut = () => Response.json({ status: 401, title: 'Unauthorized' }, { status: 401 })
const problem = (status: number, code: string, extra = {}) =>
  Response.json({ status, code, title: 'server text', ...extra }, { status })

async function signIn(email = 'sara@example.test', password = 'secret-word1') {
  await userEvent.type(await screen.findByLabelText('Email'), email)
  await userEvent.type(screen.getByLabelText('Password'), password)
  await userEvent.click(screen.getByRole('button', { name: /sign in/i }))
}

describe('App', () => {
  beforeEach(async () => {
    fetchMock.mockReset()
    vi.stubGlobal('fetch', fetchMock)
    await i18n.changeLanguage('en')
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('signs in and out', async () => {
    fetchMock.mockResolvedValueOnce(signedOut()).mockResolvedValueOnce(session())
    render(<App />)
    await signIn(' sara@example.test ')

    expect(await screen.findByText('Welcome')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenLastCalledWith(
      '/api/auth/login',
      expect.objectContaining({ method: 'POST', body: '{"email":"sara@example.test","password":"secret-word1"}' }),
    )

    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
    await userEvent.click(screen.getByRole('button', { name: /sign out/i }))
    expect(await screen.findByLabelText('Email')).toBeInTheDocument()
  })

  it('asks for the language at the first login, before anything else, and saves it', async () => {
    fetchMock.mockResolvedValueOnce(
      Response.json({ email: 'sara@example.test', name: null, roles: [], idleMinutes: 30, language: null, mustChangePassword: true, permissions: [] }),
    )
    render(<App />)
    expect(await screen.findByText('Choose your language')).toBeInTheDocument()
    expect(screen.queryByLabelText('Temporary password')).not.toBeInTheDocument()

    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
    await userEvent.click(screen.getByRole('button', { name: 'العربية' }))

    expect(await screen.findByRole('heading', { name: 'اختر كلمة المرور الخاصة بك' })).toBeInTheDocument()
    expect(document.documentElement).toHaveAttribute('dir', 'rtl')
    expect(fetchMock).toHaveBeenLastCalledWith(
      '/api/auth/language', expect.objectContaining({ method: 'PUT', body: '{"language":"ar"}' }),
    )
  })

  it('opens in the saved language, and saves another one', async () => {
    fetchMock.mockResolvedValueOnce(
      Response.json({ email: 'sara@example.test', name: null, roles: [], idleMinutes: 30, language: 'ar', mustChangePassword: false, permissions: [] }),
    )
    render(<App />)
    expect(await screen.findByText('مرحبًا', { exact: false })).toBeInTheDocument()

    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
    await userEvent.click(screen.getByText('English'))
    expect(await screen.findByText('Welcome')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenLastCalledWith(
      '/api/auth/language', expect.objectContaining({ body: '{"language":"en"}' }),
    )
  })

  it('groups the menu, and shows only what the user may open', async () => {
    fetchMock.mockResolvedValueOnce(session(['vehicle.view', 'admin.settings.manage']))
    render(<App />)
    const menu = within(await screen.findByRole('navigation', { name: 'Menu' }))
    expect(menu.getByText('Fleet')).toBeInTheDocument()
    expect(menu.getByText('Administration')).toBeInTheDocument()
    expect(menu.queryByText('Company')).not.toBeInTheDocument()
    expect(menu.getAllByRole('link').map((link) => link.textContent)).toEqual(['Home', 'My profile', 'Vehicles', 'Settings'])
  })

  it('shows the user their own name and roles', async () => {
    fetchMock.mockResolvedValueOnce(
      Response.json({
        email: 'sara@example.test', name: 'Sara Ali', roles: ['Accountant'], idleMinutes: 30, language: 'en',
        mustChangePassword: false, permissions: [],
      }),
    )
    render(<App />)
    expect(await screen.findByText('Sara Ali')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('link', { name: 'My profile' }))
    expect(await screen.findByRole('heading', { name: 'My profile' })).toBeInTheDocument()
    expect(screen.getByText('Accountant')).toBeInTheDocument()
    expect(screen.getByText('sara@example.test')).toBeInTheDocument()
    window.history.replaceState(null, '', '/')
  })

  it('stays signed in after a page reload', async () => {
    fetchMock.mockResolvedValueOnce(session())
    render(<App />)
    expect(await screen.findByText('sara@example.test')).toBeInTheDocument()
  })

  it('says what is missing without calling the server', async () => {
    fetchMock.mockResolvedValueOnce(signedOut())
    render(<App />)
    await userEvent.type(await screen.findByLabelText('Email'), 'sara')
    await userEvent.click(screen.getByRole('button', { name: /sign in/i }))

    expect(await screen.findByText(/This is not a full email/)).toBeInTheDocument()
    expect(await screen.findByText('Write your password')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it.each([
    [problem(401, 'invalid_credentials'), 'Wrong email or password'],
    [problem(403, 'account_locked', { minutes: 15 }), 'Minutes to wait: 15'],
    [problem(403, 'account_deactivated'), 'Ask your administrator'],
    [problem(429, 'too_many_requests'), 'Wait one minute'],
  ])('explains a refused login (%#)', async (answer, expected) => {
    fetchMock.mockResolvedValueOnce(signedOut()).mockResolvedValueOnce(answer)
    render(<App />)
    await signIn()

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent(expected)
    expect(alert).not.toHaveTextContent('server text')
    expect(screen.getByLabelText('Password')).toHaveValue('')
    expect(screen.getByLabelText('Email')).toHaveValue('sara@example.test')
  })

  it('shows the login page in Arabic, right to left', async () => {
    fetchMock.mockResolvedValueOnce(signedOut())
    render(<App />)
    await userEvent.click(await screen.findByText('العربية'))
    expect(await screen.findByLabelText('كلمة المرور')).toBeInTheDocument()
    expect(document.documentElement).toHaveAttribute('dir', 'rtl')
    expect(document.documentElement).toHaveAttribute('lang', 'ar')
  })

  it('shows the reference after a server error', async () => {
    fetchMock.mockResolvedValueOnce(problem(500, 'unexpected_error', { traceId: 'abc123' }))
    render(<App />)
    expect(await screen.findByRole('alert')).toHaveTextContent('abc123')
  })

  it('recovers with "Try again" when the server was unreachable', async () => {
    fetchMock.mockRejectedValueOnce(new TypeError('Failed to fetch')).mockResolvedValueOnce(session())
    render(<App />)
    expect(await screen.findByText('Cannot reach the system')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: /try again/i }))
    expect(await screen.findByText('Welcome')).toBeInTheDocument()
  })

  it('treats an answer that is not JSON as unreachable', async () => {
    fetchMock.mockResolvedValueOnce(new Response('<html>proxy error</html>', { status: 502 }))
    render(<App />)
    expect(await screen.findByText('Cannot reach the system')).toBeInTheDocument()
  })

  it('hides the page after 30 minutes without activity', async () => {
    vi.useFakeTimers()
    fetchMock.mockResolvedValueOnce(session())
    render(<App />)
    await act(() => vi.advanceTimersByTimeAsync(0)) // Lets the page appear before time passes.
    await act(() => vi.advanceTimersByTimeAsync(29 * MINUTE))
    expect(screen.getByText('Welcome')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledTimes(1)

    fetchMock.mockResolvedValueOnce(signedOut())
    await act(() => vi.advanceTimersByTimeAsync(MINUTE))
    expect(screen.getByText('You were signed out. Please sign in again.')).toBeInTheDocument()
    expect(fetchMock.mock.lastCall?.[1]?.headers).toHaveProperty('X-Fems-Passive')
  })

  it('keeps the session alive while the user works without sending requests', async () => {
    vi.useFakeTimers()
    fetchMock.mockImplementation(() => Promise.resolve(session()))
    render(<App />)
    await act(() => vi.advanceTimersByTimeAsync(0))
    await act(() => vi.advanceTimersByTimeAsync(MINUTE / 2))
    fireEvent.keyDown(document.body)
    expect(fetchMock).toHaveBeenCalledTimes(1)

    await act(() => vi.advanceTimersByTimeAsync(MINUTE))
    fireEvent.keyDown(document.body)
    expect(fetchMock).toHaveBeenCalledTimes(2)
    expect(fetchMock.mock.lastCall?.[1]?.headers).not.toHaveProperty('X-Fems-Passive')
  })
})
